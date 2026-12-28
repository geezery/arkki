using System.Text;

namespace Arkki.Pdf.Reading;

/// <summary>
/// Reads an existing PDF file so that its pages can be imported into a <see cref="PdfDocument"/>.
/// Supports cross-reference tables and streams, object streams, incremental updates, and
/// rebuilds a damaged cross-reference by scanning the file. Encrypted files open with their user or owner
/// password. A reader is immutable after <see cref="Open(byte[], string?)"/> apart from an internal object cache,
/// so one reader is used by one thread at a time.
/// </summary>
public sealed partial class PdfReader
{
    private readonly ReadOnlyMemory<byte> _data;
    private readonly Dictionary<int, ObjectEntry> _xref = [];
    private readonly Dictionary<int, PdfValue> _cache = [];
    private readonly Dictionary<int, (PdfParser Parser, int[] Offsets, int First)> _objectStreams = [];
    private readonly HashSet<int> _resolving = [];
    private PdfDict _trailer = new([]);
    private readonly List<ReaderPage> _pages = [];

    private SourceStructure? _structure;
    private bool _structureRead;

    /// <summary>The file's tags; null when it has none.</summary>
    internal SourceStructure? Structure
    {
        get
        {
            if (_structureRead) return _structure;
            _structureRead = true;
            return _structure = SourceStructure.Read(this);
        }
    }

    private PdfReader(ReadOnlyMemory<byte> data, PdfReaderOptions options)
    {
        _data = data;
        Options = options;
        _password = options.Password;
        _parseLeft = 4L * data.Length + (16 << 20);
    }

    /// <summary>The version from the file header, for example "1.7".</summary>
    public string Version { get; private set; } = "1.4";

    /// <summary>Number of pages.</summary>
    public int PageCount => _pages.Count;

    /// <summary>Page size in points, as the page's crop box (falling back to its media box) gives it, before rotation.</summary>
    public (double Width, double Height) GetPageSize(int index)
    {
        ReaderPage p = _pages[index];
        double[] box = p.Box;
        return (Math.Abs(box[2] - box[0]), Math.Abs(box[3] - box[1]));
    }

    /// <summary>The page's /Rotate, normalised to 0, 90, 180 or 270.</summary>
    public int GetPageRotation(int index)
    {
        int r = (Resolve(_pages[index].Rotate) as PdfNumber)?.IntValue ?? 0;
        r = ((r % 360) + 360) % 360;
        return r - r % 90;
    }

    /// <summary>
    /// The text of a page (zero-based), in drawing order, with a line break where the baseline
    /// moves. Meant for tests and search, not for layout reconstruction.
    /// </summary>
    /// <exception cref="InvalidDataException">The page holds more text than any real page does, or is damaged.</exception>
    public string ExtractText(int pageIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(pageIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(pageIndex, PageCount);
        return new TextExtractor(this).Extract(_pages[pageIndex]);
    }

    /// <summary>The text of every page, pages separated by a blank line.</summary>
    /// <exception cref="InvalidDataException">A page is damaged, or goes over a limit of <see cref="PdfReaderOptions"/>.</exception>
    public string ExtractText() => string.Join("\n\n", Enumerable.Range(0, PageCount).Select(ExtractText));

    /// <summary>Reads a PDF file. An encrypted file opens with its user or owner password (or none, when its user password is empty).</summary>
    /// <exception cref="InvalidDataException">The data is not a PDF file, or is damaged beyond repair.</exception>
    /// <exception cref="PdfPasswordException">The file is encrypted and the password does not open it.</exception>
    public static PdfReader Open(byte[] data, string? password = null)
    {
        ArgumentNullException.ThrowIfNull(data);
        return OpenCore(data, password is null ? PdfReaderOptions.Default : new PdfReaderOptions { Password = password });
    }

    /// <summary>Reads a PDF from a stream, which is read to its end and stays open.</summary>
    /// <exception cref="InvalidDataException">The data is not a PDF file, or is damaged beyond repair.</exception>
    /// <exception cref="PdfPasswordException">The file is encrypted and the password does not open it.</exception>
    public static PdfReader Open(Stream stream, string? password = null)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return Open(ms.ToArray(), password);
    }

    private readonly string? _password;
    private Security.Decryptor? _decryptor;
    private int _encryptNumber = -1;

    /// <summary>True when the file is encrypted (and was opened with a password that works).</summary>
    public bool IsEncrypted => _decryptor is not null;

    /// <summary>What the file permits a reader without the owner password; <see cref="PdfPermissions.All"/> for an unencrypted file or the owner.</summary>
    public PdfPermissions Permissions => _decryptor is null || _decryptor.IsOwner ? PdfPermissions.All : (PdfPermissions)_decryptor.Permissions & PdfPermissions.All;

    internal IReadOnlyList<ReaderPage> Pages => _pages;

    internal PdfDict? Catalog => Resolve(_trailer.Get("Root")) as PdfDict;
    internal PdfDict? AcroForm => Resolve(Catalog?.Get("AcroForm")) as PdfDict;
    internal PdfDict Trailer => _trailer;
    internal ReadOnlyMemory<byte> Data => _data;
    internal double[]? ReadRect(PdfValue? value) => ReadBox(value);

    /// <summary>The form fields (AcroForm) of the document, by their fully qualified names.</summary>
    /// <exception cref="InvalidDataException">The form is damaged.</exception>
    public IReadOnlyList<PdfFormField> GetFormFields() => new FormFieldReader(this).Read();

    // ---- Loading -----------------------------------------------------------------------------

    private void Load()
    {
        ReadOnlySpan<byte> s = _data.Span;
        int header = s[..Math.Min(s.Length, 1024)].IndexOf("%PDF-"u8);
        if (header < 0) throw new InvalidDataException("Not a PDF file: the %PDF header is missing.");
        int v = header + 5, ve = v;
        while (ve < s.Length && ve < v + 4 && (char.IsAsciiDigit((char)s[ve]) || s[ve] == '.')) ve++;
        if (ve > v) Version = Encoding.ASCII.GetString(s[v..ve]);

        bool ok = false;
        try
        {
            if (new CrossReferenceLoader(this, _xref, _sections).Read() is PdfDict trailer)
            {
                _trailer = trailer;
                ok = LoadPages();
            }
        }
        catch (Exception e) when (IsDamage(e)) { }
        if (!ok)
        {
            // The cross-reference is missing or wrong: rebuild it by scanning the file.
            WasRebuilt = true;
            _sections.Clear();
            _xref.Clear(); _cache.Clear(); _objectStreams.Clear(); _objStmNumbers.Clear(); _pages.Clear();
            // Decryption set up from the damaged sections is set up again from the trailer the scan finds.
            _decryptor = null; _encryptNumber = -1;
            _trailer = new CrossReferenceLoader(this, _xref, _sections).Rebuild();
            if (!LoadPages()) throw new InvalidDataException("The PDF file has no document catalog.");
        }
    }

    /// <summary>Sets up decryption from the /Encrypt of <paramref name="trailer"/>, once; nothing for a file without one.</summary>
    /// <exception cref="PdfPasswordException">The password does not open the file.</exception>
    internal void StartDecryption(PdfDict trailer)
    {
        if (trailer.Get("Encrypt") is null or PdfNull || _decryptor is not null) return;
        if (trailer.Get("Encrypt") is PdfRef er) _encryptNumber = er.Number;
        if (Resolve(trailer.Get("Encrypt")) is not PdfDict enc) throw new InvalidDataException("The encryption dictionary is missing.");
        byte[] id0 = Resolve(trailer.Get("ID")) is PdfArray ids && ids.Items.Count > 0 && Resolve(ids.Items[0]) is PdfString s0 ? s0.Bytes : [];
        _decryptor = new Security.Decryptor(enc, id0, _password, Resolve);
        // Objects read so far were read encrypted; read them again.
        _cache.Clear();
        _objectStreams.Clear();
    }

    /// <summary>Damage the reader may work around. A limit the application set is not: it has to reach the application.</summary>
    internal static bool IsDamage(Exception e) =>
        !ReaderLimit.IsLimit(e) && e is InvalidDataException or FormatException or OverflowException or ArgumentException or IndexOutOfRangeException;

    private bool LoadPages()
    {
        StartDecryption(_trailer);
        if (Resolve(_trailer.Get("Root")) is not PdfDict root || root.Get("Pages") is not PdfRef pagesRef) return false;
        CollectPages(pagesRef, new Inherited(null, null, null, null), [], new(ReferenceEqualityComparer.Instance), 0);
        return true;
    }

    private readonly Dictionary<(int Stream, int Index), int> _objStmNumbers = [];
    private int ObjectStreamNumber(int stream, int index) => _objStmNumbers.TryGetValue((stream, index), out int n) ? n : -1;

    /// <summary>Drops an object read before the scan found a newer version of it.</summary>
    internal void Forget(int number) => _cache.Remove(number);

    // ---- Objects -----------------------------------------------------------------------------

    /// <summary>Follows references until a direct value; returns null for missing objects.</summary>
    internal PdfValue? Resolve(PdfValue? value)
    {
        for (int hops = 0; value is PdfRef r && hops < 32; hops++) value = GetObject(r.Number);
        return value is PdfRef ? null : value;
    }

    /// <summary>The generation number an object is stored under; 0 for one in an object stream or not in the file.</summary>
    /// <summary>True when the file keeps objects packed in object streams: what is written from it can do the same.</summary>
    internal bool PacksObjects => _xref.Values.Any(e => e.Type == 2);

    internal int GenerationOf(int number) => _xref.TryGetValue(number, out ObjectEntry e) && e.Type == 1 ? e.Index : 0;

    internal PdfValue? GetObject(int number)
    {
        if (_cache.TryGetValue(number, out PdfValue? cached)) return cached;
        if (!_xref.TryGetValue(number, out ObjectEntry e) || e.Type == 0) return null;
        // A stream whose /Length is another stream, whose /Length is another, and so on for tens of thousands, is
        // read depth first: refused as damage while there is still stack left to throw on.
        if (!System.Runtime.CompilerServices.RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw new InvalidDataException("Objects reference each other too deeply.");
        CheckOverlap();
        if (!_resolving.Add(number)) return null; // a /Length that refers back to its own stream
        PdfParser? p = null;
        int start = 0;
        try
        {
            PdfValue value;
            if (e.Type == 1)
            {
                if (e.Offset < 0 || e.Offset >= _data.Length) throw new InvalidDataException($"Object {number} has an offset outside the file.");
                start = (int)e.Offset;
                p = new PdfParser(_data) { MaxDepth = Options.MaxNestingDepth, Position = start, ResolveLength = r => Resolve(r) };
                var (num, gen) = p.ReadObjectHeader();
                if (num != number) throw new InvalidDataException($"Object {number} is not at its cross-reference offset.");
                value = p.ReadObject(allowStream: true);
                if (_decryptor is not null && number != _encryptNumber) value = Decrypt(value, number, gen, 0);
            }
            else
            {
                var (parser, offsets, first) = OpenObjectStream((int)e.Offset);
                if (e.Index >= offsets.Length) return null;
                p = parser;
                p.Position = start = first + offsets[e.Index];
                value = p.ReadObject();
            }
            _cache[number] = value;
            return value;
        }
        catch (Exception ex) when (IsDamage(ex) && ex is not InvalidDataException)
        {
            throw new InvalidDataException($"Object {number} is damaged: {ex.Message}", ex);
        }
        finally
        {
            _resolving.Remove(number);
            if (p is not null) _parseLeft -= p.Position - start;
        }
    }

    private PdfValue Decrypt(PdfValue value, int num, int gen, int depth)
    {
        if (depth > Internal.PdfSerializer.MaxDepth) throw new InvalidDataException("Objects are nested too deeply.");
        switch (value)
        {
            case PdfString s:
                return new PdfString(_decryptor!.DecryptString(s.Bytes, num, gen), s.Hex);
            case PdfArray a:
                return new PdfArray([.. a.Items.Select(i => Decrypt(i, num, gen, depth + 1))]);
            case PdfStream st:
            {
                var entries = st.Entries.Select(e => new KeyValuePair<string, PdfValue>(e.Key, Decrypt(e.Value, num, gen, depth + 1))).ToList();
                bool plain = st.IsType("XRef") || (st.IsType("Metadata") && !_decryptor!.EncryptMetadata);
                return new PdfStream(entries, plain ? st.Data : _decryptor!.DecryptStream(st.Data.ToArray(), num, gen));
            }
            case PdfDict d:
                return new PdfDict([.. d.Entries.Select(e => new KeyValuePair<string, PdfValue>(e.Key, Decrypt(e.Value, num, gen, depth + 1)))]);
            default:
                return value;
        }
    }

    private (PdfParser Parser, int[] Offsets, int First) OpenObjectStream(int number)
    {
        if (_objectStreams.TryGetValue(number, out var open)) return open;
        if (GetObject(number) is not PdfStream st) throw new InvalidDataException($"Object stream {number} is missing.");
        byte[] data = Decode(st);
        _parseLeft += 4L * data.Length;
        int n = (Resolve(st.Get("N")) as PdfNumber)?.IntValue ?? 0;
        int first = (Resolve(st.Get("First")) as PdfNumber)?.IntValue ?? 0;
        var p = new PdfParser(data) { MaxDepth = Options.MaxNestingDepth };
        // Every object takes at least four bytes of the header; a count the stream cannot hold is damage, not a reason to allocate.
        if (n < 0 || n > data.Length / 4 + 1) throw new InvalidDataException($"Object stream {number} claims more objects than it holds.");
        var offsets = new int[n];
        for (int i = 0; i < n; i++)
        {
            string objNum = p.ReadToken(), off = p.ReadToken();
            if (!int.TryParse(objNum, out int on) || !int.TryParse(off, out offsets[i]))
                throw new InvalidDataException($"Object stream {number} has a malformed header.");
            _objStmNumbers[(number, i)] = on;
        }
        var result = (p, offsets, first);
        _objectStreams[number] = result;
        return result;
    }

    // ---- Pages -------------------------------------------------------------------------------

    private sealed record Inherited(PdfValue? Resources, PdfValue? MediaBox, PdfValue? CropBox, PdfValue? Rotate);

    // The kids walked are remembered too: thousands of nodes can share one long list of them.
    private void CollectPages(PdfRef nodeRef, Inherited inherited, HashSet<int> visited, HashSet<PdfArray> walked, int depth)
    {
        if (depth > ReaderLimits.PageTreeDepth || !visited.Add(nodeRef.Number)) return;
        if (Resolve(nodeRef) is not PdfDict node) return;
        var here = new Inherited(
            node.Get("Resources") ?? inherited.Resources,
            node.Get("MediaBox") ?? inherited.MediaBox,
            node.Get("CropBox") ?? inherited.CropBox,
            node.Get("Rotate") ?? inherited.Rotate);
        if (Resolve(node.Get("Kids")) is PdfArray kids && !node.IsType("Page"))
        {
            if (!walked.Add(kids)) return;
            foreach (PdfValue kid in kids.Items)
                if (kid is PdfRef kr) CollectPages(kr, here, visited, walked, depth + 1);
            return;
        }
        if (_pages.Count >= Options.MaxPages)
            throw ReaderLimit.Exceeded($"The file has more than {Options.MaxPages} pages", nameof(PdfReaderOptions.MaxPages));
        double[] box = ReadBox(here.CropBox) ?? ReadBox(here.MediaBox) ?? [0, 0, 612, 792];
        _pages.Add(new ReaderPage(nodeRef, node, here.Resources, here.MediaBox, here.CropBox, here.Rotate, box));
    }

    private double[]? ReadBox(PdfValue? value) =>
        Resolve(value) is PdfArray a && a.Items.Count == 4 && a.Items.All(i => Resolve(i) is PdfNumber)
            ? [.. a.Items.Select(i => ((PdfNumber)Resolve(i)!).Value)]
            : null;

}

/// <summary>A page of a read document, with the attributes it inherits from the page tree.</summary>
internal sealed record ReaderPage(PdfRef Ref, PdfDict Dict, PdfValue? Resources, PdfValue? MediaBox, PdfValue? CropBox, PdfValue? Rotate, double[] Box);
