using System.IO.Compression;
using Arkki.Pdf.Internal;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf;

/// <summary>
/// One page of an existing PDF, or an SVG file, as a picture: a letterhead kept as a PDF, or a logo that exists only as
/// vector art.
/// It is drawn with <see cref="PdfCanvas.Graphic"/> or placed in the flow with <see cref="Layout.ImageBox"/>, and stays
/// vector: nothing is rendered to pixels. The page is shown the way a viewer shows it, turned by its rotation and cut
/// to its crop box; its links, form fields and other annotations are not part of the picture. Instances are
/// immutable: load a letterhead once at start-up and reuse it in every document, from any thread. A document stores
/// the page's content, fonts and images once, however many of its pages draw it.
/// </summary>
public sealed class PdfGraphic
{
    private readonly GraphicPiece[] _pieces;   // the form is the first; the rest is what its resources reference
    private readonly double _x0, _y0, _boxWidth, _boxHeight;
    private readonly int _rotation;
    private Action<PdfWriter, int>[] _externals { get; init; } = []; // fonts and images, which write themselves

    private PdfGraphic(GraphicPiece[] pieces, double x0, double y0, double boxWidth, double boxHeight, int rotation)
    {
        _pieces = pieces;
        _x0 = x0; _y0 = y0; _boxWidth = boxWidth; _boxHeight = boxHeight;
        _rotation = rotation;
    }

    /// <summary>Width in points, as the page is shown: a page turned on its side reports its sides swapped.</summary>
    public double Width => _rotation is 90 or 270 ? _boxHeight : _boxWidth;

    /// <summary>Height in points, as the page is shown.</summary>
    public double Height => _rotation is 90 or 270 ? _boxWidth : _boxHeight;

    /// <summary>Makes a graphic of one page of a PDF file.</summary>
    /// <param name="pdf">The file's bytes.</param>
    /// <param name="pageIndex">Which page, counting from zero.</param>
    /// <param name="password">The user or owner password of an encrypted file.</param>
    /// <exception cref="InvalidDataException">The data is not a PDF file, is damaged beyond repair or has no pages.</exception>
    /// <exception cref="PdfPasswordException">The file is encrypted and the password does not open it.</exception>
    /// <exception cref="NotSupportedException">The page's content is stored in a way Arkki does not read.</exception>
    public static PdfGraphic Load(byte[] pdf, int pageIndex = 0, string? password = null)
    {
        ArgumentNullException.ThrowIfNull(pdf);
        ArgumentOutOfRangeException.ThrowIfNegative(pageIndex);
        PdfReader reader = PdfReader.Open(pdf, password);
        if (reader.PageCount == 0) throw new InvalidDataException("The PDF file has no pages.");
        if (pageIndex >= reader.PageCount)
            throw new ArgumentOutOfRangeException(nameof(pageIndex), pageIndex, $"The file has {reader.PageCount} pages; pass an index from 0 to {reader.PageCount - 1}.");
        try
        {
            return new Builder(reader).Build(pageIndex);
        }
        catch (Exception e) when (e is ArgumentException or IndexOutOfRangeException or OverflowException or FormatException)
        {
            throw new InvalidDataException("The PDF page is damaged: " + e.Message, e);
        }
    }

    /// <summary>
    /// Makes a graphic of an SVG file: a logo, an icon or a chart, which stays vector. It draws shapes and paths,
    /// transformations, gradients, patterns, clipping, masks, opacity, markers, text in the fonts of
    /// <paramref name="options"/>, PNG and JPEG pictures inside the file, and style sheets with simple selectors. A pixel is
    /// 3/4 of a point.
    /// <para>A file that uses anything else is refused, never drawn with a part missing: filters, blend modes, animation,
    /// scripts, HTML content, text along a path, and links to other files, of which none is ever opened.</para>
    /// <para>Unlike a page of another PDF, the graphic can be used in a PDF/A or PDF/UA-1 document: its fonts are embedded.</para>
    /// </summary>
    /// <param name="svg">The text of the file.</param>
    /// <param name="options">The fonts of its text, and the colour of <c>currentColor</c>; null for a file without text.</param>
    /// <exception cref="InvalidDataException">The text is not SVG, is damaged, or draws more than any drawing does.</exception>
    /// <exception cref="NotSupportedException">The file uses something Arkki does not draw; the message names it and its line.</exception>
    /// <exception cref="ArgumentException">The file has text, and no font was given that has its characters.</exception>
    public static PdfGraphic FromSvg(string svg, SvgOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(svg);
        return FromSvg(new StringReader(svg), options);
    }

    /// <summary>Makes a graphic of the bytes of an SVG file, as <see cref="FromSvg(string, SvgOptions?)"/> does. The coding is UTF-8 or what the file says; a compressed .svgz file is unpacked.</summary>
    /// <param name="svg">The file's bytes.</param>
    /// <param name="options">The fonts of its text, and the colour of <c>currentColor</c>; null for a file without text.</param>
    /// <exception cref="InvalidDataException">The file is not SVG, is damaged, or draws more than any drawing does.</exception>
    /// <exception cref="NotSupportedException">The file uses something Arkki does not draw; the message names it and its line.</exception>
    /// <exception cref="ArgumentException">The file has text, and no font was given that has its characters.</exception>
    public static PdfGraphic FromSvg(byte[] svg, SvgOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(svg);
        return FromSvg(Svg.SvgText.Decode(svg), options);
    }

    private static PdfGraphic FromSvg(TextReader text, SvgOptions? options)
    {
        Svg.SvgRenderer.Result r = Svg.SvgRenderer.Render(text, options ?? new SvgOptions());
        return new PdfGraphic(r.Pieces, 0, 0, r.Width, r.Height, 0) { _externals = r.Externals, IsMadeHere = true, HasTransparency = r.Transparent, IsCmyk = r.Cmyk, Fonts = r.Fonts };
    }

    /// <summary>True for a graphic Arkki drew itself, so that it is known what is in it.</summary>
    internal bool IsMadeHere { get; private init; }

    /// <summary>True when it blends with what lies under it; known only of one made here.</summary>
    internal bool HasTransparency { get; private init; }

    /// <summary>The fonts the text of a drawing is written in, each embedded as a subset; none for a page of a PDF.</summary>
    internal IReadOnlyList<PdfFont> Fonts { get; private init; } = [];

    /// <summary>True when a picture in it is CMYK; known only of one made here.</summary>
    internal bool IsCmyk { get; private init; }

    /// <summary>
    /// The matrix, in canvas coordinates, that puts the page as shown into the rectangle: the crop box's corners land
    /// on the rectangle's, after the page's rotation.
    /// </summary>
    internal (double A, double B, double C, double D, double E, double F) Placement(double x, double y, double width, double height)
    {
        double w = width, h = height;
        // The page's own space has y up and its origin wherever the crop box says; the canvas has y down.
        return _rotation switch
        {
            90 => (0, h / _boxWidth, w / _boxHeight, 0, x - _y0 * w / _boxHeight, y - _x0 * h / _boxWidth),
            180 => (-w / _boxWidth, 0, 0, h / _boxHeight, x + w + _x0 * w / _boxWidth, y - _y0 * h / _boxHeight),
            270 => (0, -h / _boxWidth, -w / _boxHeight, 0, x + w + _y0 * w / _boxHeight, y + h + _x0 * h / _boxWidth),
            _ => (w / _boxWidth, 0, 0, -h / _boxHeight, x - _x0 * w / _boxWidth, y + h + _y0 * h / _boxHeight),
        };
    }

    /// <summary>Writes the form and everything it references; returns the form's object number.</summary>
    internal int Write(PdfWriter w)
    {
        var ids = new int[_pieces.Length];
        for (int i = 0; i < ids.Length; i++) ids[i] = w.Reserve();
        int[] externals = [.. _externals.Select(_ => w.Reserve())];
        var b = new ByteBuf(256);
        for (int i = 0; i < _pieces.Length; i++)
        {
            GraphicPiece p = _pieces[i];
            b.Reset();
            int from = 0;
            foreach (var (at, target) in p.Refs)
            {
                b.Bytes(p.Head.AsSpan(from, at - from)).Int(target < 0 ? externals[-1 - target] : ids[target]).Ascii(" 0 R");
                from = at;
            }
            b.Bytes(p.Head.AsSpan(from));
            if (p.Stream is null) w.WriteObject(ids[i], b.Span);
            else w.WriteRawStream(ids[i], b.Span, p.Stream);
        }
        for (int i = 0; i < externals.Length; i++) _externals[i](w, externals[i]);
        return ids[0];
    }

    /// <summary>Copies a page and what it references out of a reader, into pieces that no longer need the reader.</summary>
    private sealed class Builder(PdfReader reader)
    {
        private readonly List<GraphicPiece?> _pieces = [null];             // the form's place is kept first
        private readonly Dictionary<int, int> _index = [];          // source object number to its piece
        private readonly Queue<int> _pending = new();

        public PdfGraphic Build(int pageIndex)
        {
            ReaderPage page = reader.Pages[pageIndex];
            var (x0, y0, x1, y1) = VisibleBox(page);

            var head = new ByteBuf(256);
            var refs = new List<(int, int)>();
            head.Ascii("<< /Type /XObject /Subtype /Form /BBox [").Num(x0).Sp().Num(y0).Sp().Num(x1).Sp().Num(y1).Ascii("] /Resources ");
            if (reader.Resolve(page.Resources) is PdfDict) Write(head, refs, page.Resources!);
            else head.Ascii("<< >>");
            // A page that blends as a group (transparency) keeps doing so as a form.
            if (reader.Resolve(page.Dict.Get("Group")) is PdfDict and not PdfStream)
            {
                head.Ascii(" /Group ");
                Write(head, refs, page.Dict.Get("Group")!);
            }
            byte[] content = Content(page, head, refs);
            _pieces[0] = new GraphicPiece(head.Span.ToArray(), [.. refs], content);

            // A queue and not recursion: a long chain of objects must not become a deep stack.
            while (_pending.TryDequeue(out int number)) _pieces[_index[number]] = Copy(reader.GetObject(number) ?? PdfNull.Instance);

            return new PdfGraphic([.. _pieces.Select(p => p!)], x0, y0, x1 - x0, y1 - y0, reader.GetPageRotation(pageIndex));
        }

        /// <summary>The part of the page a viewer shows: the crop box where it lies inside the media box.</summary>
        private (double X0, double Y0, double X1, double Y1) VisibleBox(ReaderPage page)
        {
            static (double, double, double, double)? Normal(double[]? b) =>
                b is null ? null : (Math.Min(b[0], b[2]), Math.Min(b[1], b[3]), Math.Max(b[0], b[2]), Math.Max(b[1], b[3]));
            var media = Normal(reader.ReadRect(page.MediaBox));
            var crop = Normal(reader.ReadRect(page.CropBox));
            var box = crop ?? media ?? (0, 0, 612, 792);
            if (crop is var (cx0, cy0, cx1, cy1) && media is var (mx0, my0, mx1, my1))
            {
                var both = (Math.Max(cx0, mx0), Math.Max(cy0, my0), Math.Min(cx1, mx1), Math.Min(cy1, my1));
                if (both.Item3 > both.Item1 && both.Item4 > both.Item2) box = both;
            }
            var (x0, y0, x1, y1) = box;
            // The same limits a page has: a box of no size, or of an absurd one, cannot be placed.
            bool usable = double.IsFinite(x0) && double.IsFinite(y0) && double.IsFinite(x1) && double.IsFinite(y1)
                && x1 - x0 is >= 0.01 and <= 1e6 && y1 - y0 is >= 0.01 and <= 1e6 && Math.Abs(x0) <= 1e6 && Math.Abs(y0) <= 1e6;
            return usable ? box : throw new InvalidDataException("The page has no usable size.");
        }

        /// <summary>
        /// The page's content as one stream, which is what a form holds. A single content stream is taken as it is
        /// stored; several are decoded and joined, since each may be packed differently.
        /// </summary>
        private byte[] Content(ReaderPage page, ByteBuf head, List<(int, int)> refs)
        {
            PdfValue? contents = reader.Resolve(page.Dict.Get("Contents"));
            List<PdfStream> parts = contents switch
            {
                PdfStream s => [s],
                PdfArray a => [.. a.Items.Select(reader.Resolve).OfType<PdfStream>()],
                _ => [],
            };
            if (parts.Count == 0) return [];
            if (parts.Count == 1)
            {
                PdfStream only = parts[0];
                if (only.Get("Filter") is not (null or PdfNull))
                {
                    foreach (string key in (string[])["Filter", "DecodeParms"])
                    {
                        if (only.Get(key) is not { } value) continue;
                        head.Ascii(" /").Ascii(key).Sp();
                        Write(head, refs, value);
                    }
                    return only.Data.ToArray();
                }
                return Pack(only.Data.Span, head);
            }
            using var joined = new MemoryStream();
            foreach (PdfStream part in parts)
            {
                byte[] decoded = reader.Decode(part);
                if (joined.Length + decoded.Length > ReaderLimits.DecodedStreamBytes)
                    throw new InvalidDataException("The page's content is larger than Arkki reads.");
                joined.Write(decoded);
                // Operators must not run together where one stream ends and the next begins.
                joined.WriteByte((byte)'\n');
            }
            return Pack(joined.GetBuffer().AsSpan(0, (int)joined.Length), head);
        }

        /// <summary>Compresses data stored plain, once here and not in every document, when that makes it smaller.</summary>
        private static byte[] Pack(ReadOnlySpan<byte> data, ByteBuf head)
        {
            if (data.Length > 64)
            {
                using var ms = new MemoryStream(data.Length / 2 + 64);
                using (var z = new ZLibStream(ms, CompressionLevel.Optimal, leaveOpen: true)) z.Write(data);
                if (ms.Length < data.Length)
                {
                    head.Ascii(" /Filter /FlateDecode");
                    return ms.ToArray();
                }
            }
            return data.ToArray();
        }

        private GraphicPiece Copy(PdfValue value)
        {
            var head = new ByteBuf(256);
            var refs = new List<(int, int)>();
            if (value is not PdfStream stream)
            {
                Write(head, refs, value);
                return new GraphicPiece(head.Span.ToArray(), [.. refs], null);
            }
            head.Ascii("<<");
            foreach (var e in stream.Entries)
            {
                if (e.Key == "Length") continue;
                head.Ascii(" /").Bytes(System.Text.Encoding.Latin1.GetBytes(e.Key)).Sp();
                Write(head, refs, e.Value);
            }
            return new GraphicPiece(head.Span.ToArray(), [.. refs], stream.Data.ToArray());
        }

        /// <summary>Serializes a value; each reference is left out and its place noted, and its target queued for copying.</summary>
        private void Write(ByteBuf b, List<(int, int)> refs, PdfValue value) =>
            PdfSerializer.Write(b, value, r =>
            {
                // A reference to a page would pull the rest of the source file in; a picture has no use for one.
                if (reader.GetObject(r.Number) is PdfDict d && (d.IsType("Page") || d.IsType("Pages"))) return "null";
                if (!_index.TryGetValue(r.Number, out int piece))
                {
                    _index[r.Number] = piece = _pieces.Count;
                    _pieces.Add(null);
                    _pending.Enqueue(r.Number);
                }
                refs.Add((b.Length, piece));
                return "";
            });
    }
}
