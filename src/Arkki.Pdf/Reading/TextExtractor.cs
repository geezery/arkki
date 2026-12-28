using System.Text;

namespace Arkki.Pdf.Reading;

/// <summary>
/// Pulls the visible text out of a page, in content order: as plain text for tests and search, and as runs with
/// their boxes on the page. Characters are mapped through each font's /ToUnicode CMap, encoding and
/// glyph names; one that nothing identifies is U+FFFD, and is counted for the read report. In the plain text a new line starts when the baseline moves, and a space is inserted when text
/// jumps right on the same line, using the font widths to know where the previous text ended. Text inside form
/// XObjects is read too. Type 3 fonts and vertical writing are not handled.
/// </summary>
internal sealed class TextExtractor(PdfReader reader)
{
    private readonly TextFonts _fonts = new(reader);
    private readonly HashSet<PdfStream> _activeForms = new(ReferenceEqualityComparer.Instance);
    private long _contentBudget = ReaderLimits.DecodedStreamBytes, _formBudget = ReaderLimits.DecodedStreamBytes;
    private int _characters;
    private int _formPaintings;
    private TextRunBuilder? _runs;

    /// <summary>How many characters of each font could not be identified, by the font's name.</summary>
    public SortedDictionary<string, int> Unknown { get; } = new(StringComparer.Ordinal);

    /// <summary>Why content was left out, for each stream that could not be decoded.</summary>
    public List<string> Unreadable { get; } = [];

    /// <summary>The pictures the page paints in a coding that is not read, each once, with the name of the coding.</summary>
    public Dictionary<PdfStream, string> UnreadableImages { get; } = new(ReferenceEqualityComparer.Instance);

    private readonly HashSet<PdfStream> _images = new(ReferenceEqualityComparer.Instance);

    public string Extract(ReaderPage page)
    {
        var output = new StringBuilder();
        Interpret(page, output);
        // Where Hebrew or Arabic is drawn, the order of drawing is not the order of reading, and places are needed to tell.
        if (Fonts.BidiText.Needed(output.ToString())) return ReadingOrder.Text(new TextExtractor(reader).ExtractRuns(page));
        return output.ToString().TrimEnd('\n', ' ');
    }

    /// <summary>The page's text as runs with boxes in canvas coordinates: from the top-left corner of the crop box, y down.</summary>
    public List<PdfTextRun> ExtractRuns(ReaderPage page)
    {
        _runs = new TextRunBuilder(Math.Min(page.Box[0], page.Box[2]), Math.Max(page.Box[1], page.Box[3]));
        Interpret(page, new StringBuilder());
        return _runs.Finish();
    }

    private void Interpret(ReaderPage page, StringBuilder output)
    {
        SetResources(reader.Resolve(page.Resources) as PdfDict);
        foreach (byte[] content in ContentStreams(page.Dict.Get("Contents")))
            Run(content, output);
    }

    private IEnumerable<byte[]> ContentStreams(PdfValue? contents)
    {
        PdfValue? value = reader.Resolve(contents);
        IEnumerable<PdfValue> parts = value is PdfArray a ? a.Items : value is null ? [] : [value];
        foreach (PdfValue part in parts)
        {
            if (reader.Resolve(part) is not PdfStream s) continue;
            byte[]? data = Decode(s);
            // A page can list one stream any number of times, and each costs its decoding.
            if ((_contentBudget -= Cost(s, data)) < 0) throw new InvalidDataException("A page's content streams hold more than 256 MB together; it is refused.");
            if (data is not null) yield return data;
        }
    }

    /// <summary>What decoding a stream cost: a stream can be long and decode to nothing.</summary>
    private static long Cost(PdfStream stream, byte[]? decoded) => Math.Max(stream.Data.Length, decoded?.Length ?? 0);

    private byte[]? Decode(PdfStream stream)
    {
        try { return reader.Decode(stream); }
        catch (Exception e) when (e is NotSupportedException or InvalidDataException && !ReaderLimit.IsLimit(e))
        {
            Unreadable.Add(e.Message);
            return null;
        }
    }

    // The interpreter's state. The text matrix and the line matrix belong to a text object; the rest is graphics
    // state, which q and Q save and restore.
    private Affine _ctm = Affine.Identity, _tm = Affine.Identity, _lm = Affine.Identity;
    private readonly List<(Affine Ctm, double CharSpace, double WordSpace, double Scale, double Rise)> _saved = [];
    private int _savedFloor, _unsaved;
    private double _leading, _size = 1, _charSpace, _wordSpace, _scale = 1, _rise;
    private PdfDict? _resources, _fontResources;
    private TextFonts.FontInfo? _font;
    private bool _anyText;
    private double _lastEndX, _lastEndY;
    private int _formDepth;

    private void SetResources(PdfDict? resources)
    {
        _resources = resources;
        _fontResources = reader.Resolve(resources?.Get("Font")) as PdfDict;
    }

    private void Run(byte[] content, StringBuilder output)
    {
        var p = new PdfParser(content) { MaxDepth = reader.Options.MaxNestingDepth };
        var operands = new List<PdfValue>();
        while (true)
        {
            p.SkipWhiteAndComments();
            if (p.Position >= content.Length) break;
            byte b = content[p.Position];
            if (b is (byte)'/' or (byte)'(' or (byte)'<' or (byte)'[' or (byte)'+' or (byte)'-' or (byte)'.' || (b >= '0' && b <= '9'))
            {
                operands.Add(p.ReadObject());
                continue;
            }
            string op = p.ReadToken();
            if (op.Length == 0) { p.Position++; operands.Clear(); continue; }
            if (op == "BI") { SkipInlineImage(p, content); operands.Clear(); continue; }
            Operator(op, operands, output);
            operands.Clear();
        }
    }

    private void Operator(string op, List<PdfValue> o, StringBuilder output)
    {
        double N(int i) => i < o.Count && o[i] is PdfNumber n ? n.Value : 0;
        switch (op)
        {
            case "q":
                // Deeper than any real page nests: the state is not kept, and the matching Q restores nothing.
                if (_saved.Count - _savedFloor >= ReaderLimits.SavedStates) _unsaved++;
                else _saved.Add((_ctm, _charSpace, _wordSpace, _scale, _rise));
                break;
            case "Q":
                if (_unsaved > 0) _unsaved--;
                else if (_saved.Count > _savedFloor)
                {
                    (_ctm, _charSpace, _wordSpace, _scale, _rise) = _saved[^1];
                    _saved.RemoveAt(_saved.Count - 1);
                }
                break;
            case "cm": _ctm = new Affine(N(0), N(1), N(2), N(3), N(4), N(5)).Then(_ctm); break;
            case "BT": _tm = _lm = Affine.Identity; break;
            case "Tf":
                _size = N(1);
                _font = o.Count > 0 && o[0] is PdfName name && _fontResources?.Get(name.Encoded) is { } f && reader.Resolve(f) is PdfDict fd
                    ? _fonts.Get(fd) : null;
                break;
            case "TL": _leading = N(0); break;
            case "Tc": _charSpace = N(0); break;
            case "Tw": _wordSpace = N(0); break;
            case "Tz": _scale = N(0) / 100; break;
            case "Ts": _rise = N(0); break;
            case "Tm": _tm = _lm = new Affine(N(0), N(1), N(2), N(3), N(4), N(5)); break;
            case "Td": MoveLine(N(0), N(1)); break;
            case "TD": _leading = -N(1); MoveLine(N(0), N(1)); break;
            case "T*": MoveLine(0, -_leading); break;
            case "Tj": if (o.Count > 0) Show(o[0], output); break;
            case "'": MoveLine(0, -_leading); if (o.Count > 0) Show(o[0], output); break;
            case "\"": MoveLine(0, -_leading); if (o.Count > 2) Show(o[2], output); break;
            case "TJ":
                if (o.Count > 0 && o[0] is PdfArray items)
                {
                    foreach (PdfValue item in items.Items)
                    {
                        if (item is PdfNumber kern)
                        {
                            // A large negative adjustment is how many producers write a word space.
                            _tm = _tm.Advance(-kern.Value / 1000 * _size * _scale);
                            // Not inside a sequence that tells its own text: there the glyphs of one cluster are put in their places.
                            if (kern.Value < -250 && _actual is null && output.Length > 0 && output[^1] != ' ' && output[^1] != '\n') output.Append(' ');
                        }
                        else Show(item, output);
                    }
                }
                break;
            case "BDC":
                if (_actual is not null) _actualDepth++;
                else if (o.Count > 1 && ActualText(o[1]) is { } stands) (_actual, _actualDepth) = (stands, 1);
                break;
            case "BMC": if (_actual is not null) _actualDepth++; break;
            case "EMC":
                if (_actual is null || --_actualDepth > 0) break;
                // No glyph of the sequence had a width to stand at: its text is here, where the sequence ends.
                if (_actual.Length > 0)
                {
                    TextFonts.FontInfo font = _font ?? TextFonts.FontInfo.Fallback;
                    output.Append(_actual);
                    _runs?.Glyph(_actual, _tm.Then(_ctm), 0, 0, _rise, _size, font.Ascent, font.Descent);
                }
                _actual = null;
                break;
            case "Do": if (o.Count > 0 && o[0] is PdfName form) Form(form.Encoded, output); break;
        }
    }

    /// <summary>
    /// What the content of a sequence stands for, when it is Hebrew or Arabic: a letter and its marks may be drawn with parts
    /// that say nothing by themselves. Other text is read from its glyphs, as what a page shows.
    /// </summary>
    private string? ActualText(PdfValue properties)
    {
        if (properties is PdfName name) properties = (reader.Resolve(_resources?.Get("Properties")) as PdfDict)?.Get(name.Encoded) ?? properties;
        return (reader.Resolve(properties) as PdfDict)?.Get("ActualText") is { } value && reader.Resolve(value) is PdfString s
            && Internal.PdfSerializer.DecodeText(s.Bytes) is var text && (Fonts.BidiText.Needed(text) || ReadingOrder.IsRightToLeftMark(text)) ? text : null;
    }

    private string? _actual;
    private int _actualDepth;

    private void MoveLine(double tx, double ty)
    {
        _lm = _lm with { E = _lm.E + tx * _lm.A + ty * _lm.C, F = _lm.F + tx * _lm.B + ty * _lm.D };
        _tm = _lm;
    }

    private void Show(PdfValue value, StringBuilder output)
    {
        if (value is not PdfString s) return;
        TextFonts.FontInfo font = _font ?? TextFonts.FontInfo.Fallback;
        int step = font.CodeBytes;
        // In a sequence that tells its own text the glyphs are the parts of one cluster. Its text stands where its first
        // glyph with a width does; a vowel sign, drawn off the line and often first, neither takes the text nor counts
        // as the place where text goes on.
        bool placed = _actual is null;
        for (int i = 0; !placed && _actual!.Length > 0 && i + step <= s.Bytes.Length; i += step) placed = font.Width(Code(s.Bytes, i, step)) != 0;
        if (_anyText && placed)
        {
            // How far this text starts from where the last ended, along the direction of writing and across it.
            double length = Math.Sqrt(_tm.A * _tm.A + _tm.B * _tm.B);
            double dirX = length > 0 ? _tm.A / length : 1, dirY = length > 0 ? _tm.B / length : 0;
            double gapX = _tm.E - _lastEndX, gapY = _tm.F - _lastEndY;
            double lineHeight = Math.Max(1, Math.Abs(_size) * Math.Sqrt(_tm.C * _tm.C + _tm.D * _tm.D));
            if (Math.Abs(gapX * dirY - gapY * dirX) > lineHeight * 0.5)
            {
                if (output.Length > 0 && output[^1] != '\n') output.Append('\n');
            }
            else if (gapX * dirX + gapY * dirY > _size * 0.15 && output.Length > 0 && output[^1] is not (' ' or '\n'))
            {
                output.Append(' ');
            }
        }

        for (int i = 0; i + step <= s.Bytes.Length; i += step)
        {
            int code = Code(s.Bytes, i, step);
            string text = font.ToText(code);
            if (_actual is not null)
            {
                text = _actual.Length > 0 && font.Width(code) != 0 ? _actual : "";
                if (text.Length > 0) _actual = "";
            }
            if (text == TextFonts.FontInfo.Unknown) Unknown[font.Name] = Unknown.GetValueOrDefault(font.Name) + 1;
            if ((_characters += text.Length) > reader.Options.MaxCharactersPerPage)
                throw reader.Options.MaxCharactersPerPage < ReaderLimits.CharactersPerPage
                    ? ReaderLimit.Exceeded($"A page has more than {reader.Options.MaxCharactersPerPage} characters of text", nameof(PdfReaderOptions.MaxCharactersPerPage))
                    : new InvalidDataException($"A page has more than {ReaderLimits.CharactersPerPage} characters of text; it is refused.");
            output.Append(text);
            double width = font.Width(code) / 1000 * _size * _scale;
            // Word spacing applies to the single-byte code 32 only (ISO 32000-1, 9.3.3).
            double advance = width + (_charSpace + (step == 1 && code == 32 ? _wordSpace : 0)) * _scale;
            _runs?.Glyph(text, _tm.Then(_ctm), width, advance, _rise, _size, font.Ascent, font.Descent);
            _tm = _tm.Advance(advance);
        }
        if (!placed) return;
        _anyText = true;
        (_lastEndX, _lastEndY) = (_tm.E, _tm.F);
    }

    private static int Code(byte[] bytes, int at, int length)
    {
        int code = 0;
        for (int k = 0; k < length; k++) code = code << 8 | bytes[at + k];
        return code;
    }

    /// <summary>
    /// Runs a form XObject's content in place, as painting it does: with its matrix on top of the current one and its
    /// own resources, and with the state as it was put back afterwards.
    /// </summary>
    private void Form(string name, StringBuilder output)
    {
        if (_formDepth >= ReaderLimits.FormDepth || _formBudget <= 0 || _formPaintings >= ReaderLimits.FormPaintings) return;
        if (reader.Resolve((reader.Resolve(_resources?.Get("XObject")) as PdfDict)?.Get(name)) is not PdfStream form) return;
        if (reader.Resolve(form.Get("Subtype")) is not PdfName { Encoded: "Form" })
        {
            Picture(form);
            return;
        }
        if (!_activeForms.Add(form)) return; // a form that draws itself
        try
        {
            // Every painting counts, by number and by size, so forms that paint each other over and over end in time.
            _formPaintings++;
            byte[]? content = Decode(form);
            if ((_formBudget -= Cost(form, content)) < 0 || content is null) return;
            var state = (_ctm, _tm, _lm, _leading, _size, _charSpace, _wordSpace, _scale, _rise, _resources, _font, _savedFloor, _unsaved);
            if (reader.Resolve(form.Get("Matrix")) is PdfArray { Items.Count: 6 } m)
            {
                double M(int i) => reader.Resolve(m.Items[i]) is PdfNumber n ? n.Value : 0;
                _ctm = new Affine(M(0), M(1), M(2), M(3), M(4), M(5)).Then(_ctm);
            }
            if (reader.Resolve(form.Get("Resources")) is PdfDict own) SetResources(own);
            (_savedFloor, _unsaved) = (_saved.Count, 0);
            _formDepth++;
            Run(content, output);
            _formDepth--;
            if (_saved.Count > _savedFloor) _saved.RemoveRange(_savedFloor, _saved.Count - _savedFloor);
            PdfDict? resources;
            (_ctm, _tm, _lm, _leading, _size, _charSpace, _wordSpace, _scale, _rise, resources, _font, _savedFloor, _unsaved) = state;
            SetResources(resources);
        }
        finally { _activeForms.Remove(form); }
    }

    /// <summary>
    /// Notes a picture whose coding is not read. The filters tell, and for a JPEG its header. Nothing is decoded for this
    /// but what stands before a JPEG, as the hexadecimal digits of old files, to get at that header.
    /// </summary>
    private void Picture(PdfStream image)
    {
        if (reader.Resolve(image.Get("Subtype")) is not PdfName { Decoded: "Image" } || !_images.Add(image)) return;
        PdfValue? filter = reader.Resolve(image.Get("Filter"));
        List<PdfValue> filters = filter is PdfArray list ? list.Items : filter is null ? [] : [filter];
        foreach (PdfValue f in filters)
        {
            string name = (reader.Resolve(f) as PdfName)?.Decoded ?? "";
            if (name is "DCTDecode" or "DCT" && ReferenceEquals(f, filters[^1]))
            {
                if (!JpegDecoder.CanDecode(BeforeLastFilter(image, filters.Count))) UnreadableImages[image] = "progressive or unusual JPEG";
            }
            else if (!StreamDecoder.Reads(name)) { UnreadableImages[image] = name; return; }
        }
        if (reader.Resolve(image.Get("SMask")) is PdfStream mask) Picture(mask);
    }

    /// <summary>A picture's data as it is before its last filter; nothing when the filters before that one cannot be followed.</summary>
    private ReadOnlySpan<byte> BeforeLastFilter(PdfStream image, int filters)
    {
        if (filters == 1) return image.Data.Span;
        try { return reader.Decode(image, filters: filters - 1); }
        catch (Exception e) when (e is NotSupportedException or InvalidDataException && !ReaderLimit.IsLimit(e)) { return default; }
    }

    private static void SkipInlineImage(PdfParser p, byte[] content)
    {
        // Inline image data runs from "ID" to "EI" surrounded by white space.
        int id = content.AsSpan(p.Position).IndexOf("ID"u8);
        if (id < 0) { p.Position = content.Length; return; }
        int i = p.Position + id + 2;
        while (i + 2 < content.Length)
        {
            if (content[i] == 'E' && content[i + 1] == 'I' && PdfParser.IsWhite(content[i - 1]) && (i + 2 == content.Length || PdfParser.IsWhite(content[i + 2])))
            {
                p.Position = i + 2;
                return;
            }
            i++;
        }
        p.Position = content.Length;
    }
}
