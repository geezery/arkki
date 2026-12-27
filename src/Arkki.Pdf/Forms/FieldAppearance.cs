using System.Globalization;
using Arkki.Pdf.Internal;

namespace Arkki.Pdf;

/// <summary>Turns text into WinAnsiEncoding bytes, the encoding of the standard fonts used in generated field appearances.</summary>
internal static class WinAnsi
{
    private static readonly Dictionary<char, byte> High = new()
    {
        ['€'] = 0x80, ['‚'] = 0x82, ['ƒ'] = 0x83, ['„'] = 0x84, ['…'] = 0x85, ['†'] = 0x86, ['‡'] = 0x87, ['ˆ'] = 0x88,
        ['‰'] = 0x89, ['Š'] = 0x8A, ['‹'] = 0x8B, ['Œ'] = 0x8C, ['Ž'] = 0x8E, ['‘'] = 0x91, ['’'] = 0x92, ['“'] = 0x93,
        ['”'] = 0x94, ['•'] = 0x95, ['–'] = 0x96, ['—'] = 0x97, ['˜'] = 0x98, ['™'] = 0x99, ['š'] = 0x9A, ['›'] = 0x9B,
        ['œ'] = 0x9C, ['ž'] = 0x9E, ['Ÿ'] = 0x9F,
    };

    public static byte[] Encode(string s)
    {
        var bytes = new byte[s.Length];
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            bytes[i] = c < 0x80 || (c >= 0xA0 && c <= 0xFF) ? (byte)c : High.TryGetValue(c, out byte b) ? b : (byte)'?';
        }
        return bytes;
    }
}

/// <summary>
/// The box a field's appearance draws around its value: a background and a border, each a colour as the numbers of a
/// PDF colour operator (one for grey, three for RGB, four for CMYK) or null for none.
/// </summary>
internal sealed record FieldFrame(string? Border, string? Background, double Width = 1, bool Underline = false)
{
    /// <summary>The frame of fields created in this document: a thin grey border, as their /MK /BC says.</summary>
    public static readonly FieldFrame Created = new(FieldAppearance.BorderColor, null);

    /// <summary>The operators that paint the frame into a box of this size.</summary>
    public void Write(ByteBuf c, double width, double height)
    {
        if (Background is not null)
            c.Ascii("q ").Ascii(Background).Sp().Ascii(Operator(Background, fill: true)).Ascii(" 0 0 ").Num(width).Sp().Num(height).Ascii(" re f Q ");
        if (Border is null || Width <= 0) return;
        double half = Width / 2;
        c.Ascii("q ").Ascii(Border).Sp().Ascii(Operator(Border, fill: false)).Sp().Num(Width).Ascii(" w ");
        if (Underline) c.Num(0).Sp().Num(half).Ascii(" m ").Num(width).Sp().Num(half).Ascii(" l S Q ");
        else c.Num(half).Sp().Num(half).Sp().Num(Math.Max(0, width - Width)).Sp().Num(Math.Max(0, height - Width)).Ascii(" re S Q ");
    }

    private static string Operator(string color, bool fill) => color.Count(ch => ch == ' ') switch
    {
        0 => fill ? "g" : "G",
        2 => fill ? "rg" : "RG",
        _ => fill ? "k" : "K",
    };
}

/// <summary>
/// Where appearance streams are written: a document being saved, or an incremental update of an existing file.
/// </summary>
internal interface IAppearanceTarget
{
    /// <summary>Helvetica in WinAnsiEncoding, the font of generated field appearances.</summary>
    int Helvetica { get; }

    /// <summary>ZapfDingbats, for the tick of a check box.</summary>
    int ZapfDingbats { get; }

    /// <summary>
    /// The font chosen for field text (<see cref="PdfForm.FieldFont"/>), embedded once for every appearance that uses it,
    /// or null for Helvetica.
    /// </summary>
    AppearanceFont? FieldFont { get; }

    /// <summary>True in a tagged or an archival document, where a check box's tick is drawn as a path: ZapfDingbats is not embedded.</summary>
    bool EmbedsAll { get; }

    /// <summary>Writes an uncompressed stream with these dictionary entries and returns its object number.</summary>
    int AddStream(string dictEntries, ReadOnlySpan<byte> data);
}

/// <summary>
/// A TrueType font used by field appearances: one <see cref="PdfFont"/> outside the document's own fonts, so that the
/// glyphs of every appearance land in one subset that is written after the last appearance, under a number reserved
/// when the first one used it.
/// </summary>
internal sealed class AppearanceFont(Fonts.TrueTypeFont face, int id)
{
    /// <summary>The name appearances and /DA give the font in their resources.</summary>
    public const string ResourceName = "AkFF";

    public PdfFont Font { get; } = new(face, ResourceName, null);
    public int Id { get; } = id;

    /// <summary>The resource dictionary entry that names the font.</summary>
    public string Entry => $"/{ResourceName} {Id} 0 R";
}

/// <summary>
/// Appearance streams for form fields, shared by new fields and filled imported ones. A field created in this document
/// gets a thin grey border; a filled imported one is redrawn with the border and background its widget asks for.
/// </summary>
internal static class FieldAppearance
{
    /// <summary>The border colour of created fields, also written as their /MK /BC so viewers redraw the same.</summary>
    public const string BorderColor = "0.6 0.6 0.6";

    /// <summary>Writes the appearance of a text field or combo box showing <paramref name="value"/> and returns its object number.</summary>
    public static int Text(IAppearanceTarget ctx, double width, double height, string value, double fontSize, bool multiline, FieldFrame? frame = null)
    {
        double size = fontSize > 0 ? fontSize : Math.Clamp(height * 0.6, 4, 12);
        AppearanceFont? font = ctx.FieldFont;
        var c = new ByteBuf(128);
        frame?.Write(c, width, height);
        c.Ascii("/Tx BMC q 1 1 ").Num(Math.Max(0, width - 2)).Sp().Num(Math.Max(0, height - 2)).Ascii(" re W n BT /")
            .Ascii(font is null ? "Helv" : AppearanceFont.ResourceName).Sp().Num(size).Ascii(" Tf 0 g ");
        IReadOnlyList<string> lines = multiline ? FieldLines.Wrap(value, width - 4, text => font?.Font.Width(text, size) ?? Helvetica.Width(text, size)) : [value.Replace("\r", " ").Replace("\n", " ")];
        double leading = size * 1.15;
        // Helvetica's capitals are 0.7 of the size tall; a chosen font says its own cap height, centred the same way.
        double cap = font is null || font.Font.CapHeight <= 0 ? 0.7 : font.Font.CapHeight;
        double y = multiline ? height - 2 - size : (height - size * cap) / 2;
        c.Num(2).Sp().Num(y).Ascii(" Td ");
        for (int i = 0; i < lines.Count; i++)
        {
            if (i > 0) c.Num(0).Sp().Num(-leading).Ascii(" Td ");
            Show(c, font, lines[i], size);
            c.Sp();
        }
        c.Ascii("ET Q EMC");
        return Form(ctx, width, height, c, $"/Font << {FontEntry(ctx, font)} >>");
    }

    /// <summary>
    /// Writes the appearance of a list box: its options from the first one down, the chosen ones on a highlight.
    /// Options that do not fit are clipped; a viewer scrolls them when the reader uses the field.
    /// </summary>
    public static int List(IAppearanceTarget ctx, double width, double height, IReadOnlyList<string> options, IReadOnlyCollection<int> selected,
        double fontSize, FieldFrame? frame = null)
    {
        double size = fontSize > 0 ? fontSize : 10;
        double leading = size * 1.25;
        AppearanceFont? font = ctx.FieldFont;
        var c = new ByteBuf(256);
        frame?.Write(c, width, height);
        c.Ascii("/Tx BMC q 1 1 ").Num(Math.Max(0, width - 2)).Sp().Num(Math.Max(0, height - 2)).Ascii(" re W n ");
        int visible = Math.Min(options.Count, (int)Math.Ceiling(Math.Max(0, height - 2) / leading));
        for (int i = 0; i < visible; i++)
            if (selected.Contains(i))
                c.Ascii("0.6 0.757 0.855 rg 1 ").Num(height - 1 - (i + 1) * leading).Sp().Num(Math.Max(0, width - 2)).Sp().Num(leading).Ascii(" re f ");
        if (visible > 0)
        {
            // The baseline that centres a line of Helvetica (ascent 0.72, descent 0.21) in its row; a chosen font
            // is centred by its own ascent and descent.
            double drop = font is null ? 0.88 : 0.625 + (font.Font.Ascent + font.Font.Descent) / 2;
            c.Ascii("BT /").Ascii(font is null ? "Helv" : AppearanceFont.ResourceName).Sp().Num(size).Ascii(" Tf 0 g ").Num(leading)
                .Ascii(" TL 3 ").Num(height - 1 - size * drop).Ascii(" Td ");
            for (int i = 0; i < visible; i++)
            {
                Show(c, font, options[i].Replace('\r', ' ').Replace('\n', ' '), size);
                c.Ascii(" T* ");
            }
            c.Ascii("ET ");
        }
        c.Ascii("Q EMC");
        return Form(ctx, width, height, c, $"/Font << {FontEntry(ctx, font)} >>");
    }

    /// <summary>Writes an appearance that is the frame alone, for a field with nothing in it yet.</summary>
    public static int Empty(IAppearanceTarget ctx, double width, double height, FieldFrame frame)
    {
        var c = new ByteBuf(64);
        frame.Write(c, width, height);
        return Form(ctx, width, height, c, "");
    }

    /// <summary>Writes the "on" (a tick) or "off" (empty) appearance of a check box.</summary>
    public static int Check(IAppearanceTarget ctx, double width, double height, bool on, FieldFrame? frame = null)
    {
        var c = new ByteBuf(96);
        frame?.Write(c, width, height);
        if (on && ctx.EmbedsAll)
        {
            double side = Math.Min(width, height), x = (width - side) / 2, y = (height - side) / 2;
            c.Ascii(" q 0 G ").Num(side * 0.12).Ascii(" w 1 J 1 j ").Num(x + side * 0.24).Sp().Num(y + side * 0.5).Ascii(" m ")
                .Num(x + side * 0.42).Sp().Num(y + side * 0.28).Ascii(" l ").Num(x + side * 0.77).Sp().Num(y + side * 0.74).Ascii(" l S Q");
            return Form(ctx, width, height, c, "");
        }
        if (on)
        {
            double size = Math.Min(width, height) * 0.8;
            c.Ascii("q BT /ZaDb ").Num(size).Ascii(" Tf 0 g ").Num((width - size * 0.75) / 2).Sp().Num((height - size * 0.7) / 2).Ascii(" Td (4) Tj ET Q");
        }
        return Form(ctx, width, height, c, on ? $"/Font << /ZaDb {ctx.ZapfDingbats} 0 R >>" : "");
    }

    /// <summary>Writes the appearance of a radio button: a ring, with a dot in it when the button is chosen.</summary>
    public static int Radio(IAppearanceTarget ctx, double width, double height, bool on)
    {
        var c = new ByteBuf(256);
        double cx = width / 2, cy = height / 2, r = Math.Max(0, Math.Min(width, height) / 2 - 0.5);
        c.Ascii("q ").Ascii(BorderColor).Ascii(" RG 1 w ");
        Circle(c, cx, cy, r).Ascii("S Q");
        if (on)
        {
            c.Ascii(" q 0 g ");
            Circle(c, cx, cy, r * 0.5).Ascii("f Q");
        }
        return Form(ctx, width, height, c, "");
    }

    /// <summary>A circle as four Bézier curves, counter-clockwise from its rightmost point.</summary>
    private static ByteBuf Circle(ByteBuf c, double cx, double cy, double r)
    {
        const double K = 0.5522847498; // the control-point distance that makes a quarter circle
        double k = r * K;
        c.Num(cx + r).Sp().Num(cy).Ascii(" m ");
        Curve(cx + r, cy + k, cx + k, cy + r, cx, cy + r);
        Curve(cx - k, cy + r, cx - r, cy + k, cx - r, cy);
        Curve(cx - r, cy - k, cx - k, cy - r, cx, cy - r);
        Curve(cx + k, cy - r, cx + r, cy - k, cx + r, cy);
        return c;

        void Curve(double x1, double y1, double x2, double y2, double x3, double y3) =>
            c.Num(x1).Sp().Num(y1).Sp().Num(x2).Sp().Num(y2).Sp().Num(x3).Sp().Num(y3).Ascii(" c ");
    }

    /// <summary>Writes the operators that show one line of text: WinAnsi bytes for Helvetica, glyph ids for a chosen font.</summary>
    private static void Show(ByteBuf c, AppearanceFont? font, string text, double size)
    {
        if (font is not null) { font.Font.Show(text, size, kerning: false, ligatures: false, c); return; }
        PdfSerializer.WriteString(c, WinAnsi.Encode(text), hex: false);
        c.Ascii(" Tj");
    }

    private static string FontEntry(IAppearanceTarget ctx, AppearanceFont? font) => font?.Entry ?? $"/Helv {ctx.Helvetica} 0 R";

    private static int Form(IAppearanceTarget ctx, double width, double height, ByteBuf content, string resources)
    {
        string bbox = string.Create(CultureInfo.InvariantCulture, $"[0 0 {width:0.###} {height:0.###}]");
        return ctx.AddStream($"/Type /XObject /Subtype /Form /BBox {bbox} /Resources << {resources} >>", content.Span);
    }
}
