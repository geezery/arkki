using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Barcodes;
using Arkki.Pdf.Fonts;
using Arkki.Pdf.Layout;
using static Arkki.Samples.Showcase.ReadingExample;

namespace Arkki.Samples.Showcase;

/// <summary>The layout engine from the inside: an element of one's own, why a page broke where it did, and templates made from code.</summary>
public static class LayoutExample
{
    /// <summary>An element the library does not have: a progress bar. It says how tall it is and draws itself.</summary>
    public sealed class Progress(double share, Color color, double height = 8) : Element
    {
        public override LayoutResult Layout(double width, double available) =>
            // Nothing is drawn when it does not fit; the layout then moves it to the next page.
            available < height ? LayoutResult.None(this) : LayoutResult.Full(new Bar(share, color, width, height));

        private sealed class Bar : Fragment
        {
            private readonly double _share;
            private readonly Color _color;

            public Bar(double share, Color color, double width, double height) => (_share, _color, Width, Height) = (Math.Clamp(share, 0, 1), color, width, height);

            public override void Draw(PdfCanvas canvas, double x, double y)
            {
                // An element of one's own says what it shows, like the ones of the library.
                canvas.BeginTag(PdfTag.Figure, string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{_share * 100:0} percent done"));
                canvas.SetFillColor(_color.WithShare(0.2));
                canvas.FillRoundedRect(x, y, Width, Height, Height / 2);
                canvas.SetFillColor(_color);
                canvas.FillRoundedRect(x, y, Math.Max(Height, Width * _share), Height, Height / 2);
                canvas.EndTag();
            }
        }
    }

    private static Color WithShare(this Color c, double share) => Shapes.Mix(Color.White, c, share);

    /// <summary>Several elements of one page drawn as a wrapper around another: a note in the margin of any element.</summary>
    public sealed class MarginBar(Element child, Color color) : Element
    {
        public override LayoutResult Layout(double width, double height)
        {
            LayoutResult r = child.Layout(width - 10, height);
            if (r.Fragment is null) return LayoutResult.None(this);
            // What did not fit goes on the next page with a bar of its own.
            return new LayoutResult(r.Status, new Marked(r.Fragment, color, width), r.Remainder is null ? null : new MarginBar(r.Remainder, color));
        }

        private sealed class Marked : Fragment
        {
            private readonly Fragment _inner;
            private readonly Color _color;

            public Marked(Fragment inner, Color color, double width) => (_inner, _color, Width, Height) = (inner, color, width, inner.Height);

            public override void Draw(PdfCanvas canvas, double x, double y)
            {
                canvas.SetFillColor(_color);
                canvas.FillRect(x, y, 2, Height);
                _inner.Draw(canvas, x + 10, y);
            }
        }
    }

    /// <summary>A project plan with the elements above, boxes with room on one side only, and lists that go on counting.</summary>
    public static byte[] Plan()
    {
        PdfDocument doc = Typeset.Document("Project plan", "Arkki");
        Plan(new Typeset(doc)).RenderTo(doc);
        return doc.ToArray();
    }

    private static readonly string[] Prose =
    [
        "The boathouse stands on the old stone quay, which was measured again in February. Two stones on the lake side have sunk by four centimetres; they are lifted before the new sill is laid, while the ice still carries the crane.",
        "The timber is pine felled on the site two winters ago and dried under cover since. The frame is cut in the workshop and raised in three days, so the only work that waits for the weather is the roof.",
        "The roof is split shingle on laths, as it was before 1960. Eleven thousand shingles are needed; nine thousand are ready, and the rest are made in March by the village school, which gets a boat trip in return.",
        "Doors and the slipway come last. The rails are straightened and used again. The winch is new, turned by hand, and strong enough for the mail boat, which spends its winters here from now on.",
        "Everyone who has given a day of work is invited to the launching on the last Saturday of August. Coffee is served from noon, and the first to row out are the two who drew the first plan in 1987.",
        "The plan is kept on the wall of the shop, and changes to it are written on this sheet, never only told.",
    ];

    private static FlowDocument Plan(Typeset type)
    {
        var body = new TextStyle(type.Serif, 11, LineHeight: 1.45);
        Color blue = Color.FromHex("#1F5EFF"), pale = Color.FromHex("#EEF3FF"), ink = body.InkColor;
        var steps = new ListBlock(body, ListMarker.Number) { Start = 4, Spacing = 4 }.Add("Pour the foundations").Add("Raise the frame").Add("Close the roof");
        var table = new Table([new TableColumn(Len.Star()) { RowHeader = true }, new TableColumn(Len.Star() with { Min = 60, Max = 120 }), new TableColumn(Len.Auto(40, 120))])
        {
            Header = [new TextBlock("Stage", body with { Bold = true }), new TextBlock("Done", body with { Bold = true }), new TextBlock("Weeks", body with { Bold = true })],
            HeaderStyle = new RowStyle(RuleBelow: blue, RuleWidth: 1.2), RowRule = pale, RuleWidth = 0.8, VerticalAlign = VAlign.Middle,
        };
        foreach (var (stage, share, weeks) in new[] { ("Ground works", 1.0, "6"), ("Frame", 0.65, "10"), ("Roof", 0.1, "4") }) table.AddRow(new TextBlock(stage, body), new Progress(share, blue), new TextBlock(weeks, body));

        // A panel drawn by two boxes: the inner one has room on the left only, the outer one a floor on its height.
        var panel = new Box(new Box(new TextBlock($"The plan has {table.RowCount} stages and {steps.Items.Count} steps; step {steps.MarkerText(0)} comes next.", body)) { Left = 12 })
            { Background = pale, BorderColor = blue, BorderWidth = 0.6, MinHeight = 60, VerticalAlign = VAlign.Middle, CornerRadius = 4 };
        return new FlowDocument
        {
            // The headings are the bookmarks, down to the second level.
            BookmarkHeadings = 2,
            PageWidth = PageSize.Portrait(PageSize.A5).Width, PageHeight = PageSize.Portrait(PageSize.A5).Height,
            Margins = new Margins(Unit.Inch(0.6), Unit.Inch(0.6), Unit.Inch(0.6), Unit.Inch(0.5)),
            PageOverlay = (c, p) =>
            {
                if (!p.IsLast) return;
                c.SetFillColor(pale);
                c.SetStrokeColor(blue);
                c.MoveTo(c.Page.Width - 60, 20);
                c.LineTo(c.Page.Width - 20, 20);
                c.LineTo(c.Page.Width - 20, 34);
                c.LineTo(c.Page.Width - 60, 34);
                c.ClosePath();
                c.FillAndStroke();
                c.SetFillColor(ink);
                c.TextCentered(body.Font, 7, c.Page.Width - 40, 30, "DRAFT");
            },
            Content = new Column(
                new KeepWithNext(new TextBlock("The boathouse", new TextStyle(type.Display, 26)) { HeadingLevel = 1 }),
                new TextBlock("Venevajan suunnitelma", body with { Italic = true }) { Language = "fi", SpaceAfter = 8 },
                panel, new Spaced(table, 14, 14), new MarginBar(new KeepTogether(steps), blue),
                new Column(Prose.Select(p => new TextBlock(p, body))) { Spacing = 8 }.Space(16, 10),
                new BarcodeBox(Checkers(9), 40, 40) { Decorative = true }),
        };
    }

    /// <summary>A symbol of another kind than the library makes: any grid of dark and light modules can be drawn.</summary>
    public static BarcodeMatrix Checkers(int size)
    {
        var matrix = new BarcodeMatrix(size, size, quietZone: 1);
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) matrix[x, y] = (x + y) % 2 == 0;
        return matrix;
    }

    /// <summary>Why each page ended where it did, what ran over its box, and where every element stands.</summary>
    public static string Explain()
    {
        PdfDocument doc = Typeset.Document("Project plan", "Arkki");
        FlowDocument plan = Plan(new Typeset(doc));
        LayoutReport report = plan.Diagnose();
        var o = new StringBuilder();
        Line(o, $"{report.PageCount} pages; two copies in one file would be {FlowDocument.DiagnoseAll(plan, plan).PageCount}; room left on the last: {plan.Measure().LastPageFree:0} pt");
        foreach (PageReport page in report.Pages)
        {
            Line(o, $"page {page.PageNumber}: {page.Used:0} of {page.Available:0} pt used, {page.Free:0} free");
            foreach (PageBreakStep s in page.Break) Line(o, $"  broke at {s.Element} ({s.Kind}), {s.RoomLeft:0} pt left, {s.Needed:0} needed, {s.Detail}{(s.LeavesOrphan ? ", one line left behind" : "")}{(s.LeavesWidow ? ", one line sent on" : "")}");
            foreach (LayoutOverflow v in page.Overflows) Line(o, $"  {v.Element} in the {v.Area} at {v.X:0}, {v.Y:0} is {v.Excess:0} pt wider than its {v.Room:0} pt{(v.IsWrapped ? ", divided" : "")}");
            foreach (ElementBox e in page.Elements.Where(e => e.Depth <= 1)) Line(o, $"  {new string(' ', e.Depth)}{e.Element}, {e.Area}: {e.X:0}, {e.Y:0}, {e.Width:0} x {e.Height:0}");
        }
        return o.ToString();
    }

    /// <summary>A layout built in code as a template: the start of one that others go on editing as JSON.</summary>
    public static string AsTemplate()
    {
        PdfDocument doc = Typeset.Document("Letter", "Arkki");
        var type = new Typeset(doc);
        var body = new TextStyle(type.Sans, 10);
        PdfImage mark = Pictures.Badge(64, Color.FromHex("#1F5EFF"));
        var theme = new TemplateTheme().SetColor("brand", Color.FromHex("#1F5EFF")).SetSize("body", 10).SetFont("text", "sans");
        var resources = new TemplateResources
        {
            Theme = theme,
            // What a template cannot say is drawn by the program.
            PageBackground = (c, _) => c.Line(20, 20, 60, 20),
            PageOverlay = (c, _) => c.Line(20, 20, 20, 60),
            LastPageOverlay = (c, p) => c.Text(type.Sans.Regular, 7, 20, c.Page.Height - 20, $"{p.PageCount} pages"),
        }.AddFont("sans", type.Sans).AddStyle("legal", new TextStyle(type.Sans, 6)).AddImage("mark", mark).AddHyphenator("finnish", new FinnishHyphenator()).AddGraphic("letterhead", PdfGraphic.Load(PageOf(mark)));
        var letter = new FlowDocument { Content = new Column(new ImageBox(mark, 32, 32) { Decorative = true, Anchor = new ImageAnchor(HAlign.Left, VAlign.Top), Crop = ImageCrop.None }, new TextBlock("Dear {{name}},", body)) };
        DocumentTemplate template = DocumentTemplate.From(letter, null, new TextBlock("Page {{page}}", body), resources);
        // Stored as UTF-8 and read back as it would be from a database.
        DocumentTemplate stored = DocumentTemplate.Parse(template.ToUtf8Json());
        stored.Bind(resources, new TemplateData().Set("name", "Aino")).RenderTo(doc);
        return $"{stored.ToJson()}\n{theme.ToJson()}\n{theme.Colors.Count} colours, {theme.Sizes.Count} sizes, {theme.Fonts.Count} fonts, a picture of {mark.Width} x {mark.Height} in {mark.EncodedLength} bytes, {doc.Pages.Count} page\n";
    }

    private static byte[] PageOf(PdfImage image)
    {
        var doc = new PdfDocument { Info = { CreationDate = Typeset.Today } };
        doc.AddPage(64, 64).Canvas.Image(image, 0, 0, 64, 64);
        return doc.ToArray();
    }

    /// <summary>Whether a font can write a text, before it is asked to; and the measures a designer wants of it.</summary>
    public static string Fonts(string text)
    {
        var doc = new PdfDocument();
        var type = new Typeset(doc);
        FontCoverage coverage = type.Display.Coverage(text);
        TrueTypeFont f = Faces.Sans;
        PdfFont used = type.Sans.Select(bold: false, italic: false);
        int glyph = f.GlyphIndex('A');
        var o = new StringBuilder();
        Line(o, $"\"{text}\": {(coverage.IsComplete ? "every character has a glyph" : $"missing {string.Join(" ", coverage.Missing)}")}; {coverage.FromFallbacks.Count} characters come from another font, {f.MissingCharacters(text).Count} are not in {f.PostScriptName} alone");
        Line(o, $"{f.PostScriptName}: {f.GlyphCount} glyphs on {f.UnitsPerEm} units, weight {f.WeightClass}, {(f.IsCff ? "CFF" : "TrueType")} outlines, fixed pitch {f.IsFixedPitch}, slant {f.ItalicAngle}");
        Line(o, $"ascender {f.Ascender}, descender {f.Descender}, line gap {f.LineGap}, capitals {f.CapHeight}, box {f.XMin} {f.YMin} {f.XMax} {f.YMax}");
        Line(o, $"underline {f.UnderlinePosition} by {f.UnderlineThickness}, strikeout {f.StrikeoutPosition} by {f.StrikeoutThickness}");
        Line(o, $"an A is {f.Advance(glyph)} units wide, a euro sign {(f.HasGlyph(0x20AC) ? "is there" : "is missing")}; at 10 pt a capital is {used.CapHeight * 10:0.##} pt tall and descends {-used.Descent * 10:0.##} pt; lines are {new TextStyle(type.Sans, 10).LineAdvance:0.##} pt apart");
        return o.ToString();
    }

    /// <summary>One amount as each language writes it, and a style of one's own.</summary>
    public static string Numbers(decimal amount)
    {
        NumberStyle yen = NumberStyle.English with { Currency = "\u00A5", Rounding = MidpointRounding.ToEven, NegativeSign = "-" };
        NumberStyle swiss = NumberStyle.German with { GroupSeparator = "\u2019", DecimalSeparator = '.', Currency = "CHF", CurrencyFirst = true };
        NumberStyle[] styles = [NumberStyle.Finnish, NumberStyle.Swedish, NumberStyle.Norwegian, NumberStyle.Danish, NumberStyle.Estonian, NumberStyle.German, NumberStyle.English, swiss];
        return $"{string.Join(" | ", styles.Select(s => s.Money(amount)))} | {yen.Money(amount, decimals: 0)}\n";
    }

    /// <summary>
    /// A table drawn on the canvas, cell by cell, and tagged by hand: what a layout's <see cref="Table"/> says of itself
    /// is said here with <see cref="PdfTagOptions"/>. The corner heads both ways, the quarters head their rows, and a
    /// cell that stands for two rows says so.
    /// </summary>
    public static byte[] TableByHand()
    {
        PdfDocument doc = Typeset.Document("Sales by quarter", "Arkki");
        var type = new Typeset(doc);
        PdfCanvas c = doc.AddPage(PageSize.A5).Canvas;
        c.Tag(PdfTag.H1, () => c.Text(type.Sans.Bold, 16, 40, 50, "Sales by quarter"));
        void Cell(PdfTag tag, PdfTagOptions options, int column, int row, string text) =>
            c.Tag(tag, options, () => c.Text(tag == PdfTag.TH ? type.Sans.Bold : type.Sans.Regular, 10, 40 + column * 90, 90 + row * 18, text));
        c.Tag(PdfTag.Table, new PdfTagOptions { Summary = "Sales in thousands of euros, a row for each quarter, a column for each region" }, () =>
        {
            c.Tag(PdfTag.TR, () =>
            {
                Cell(PdfTag.TH, new PdfTagOptions { Scope = PdfHeaderScope.Both }, 0, 0, "Quarter");
                Cell(PdfTag.TH, new PdfTagOptions { ColSpan = 2 }, 1, 0, "North and south");
            });
            c.Tag(PdfTag.TR, () =>
            {
                Cell(PdfTag.TH, new PdfTagOptions { Scope = PdfHeaderScope.Row }, 0, 1, "Q1");
                Cell(PdfTag.TD, new PdfTagOptions(), 1, 1, "120");
                Cell(PdfTag.TD, new PdfTagOptions { RowSpan = 2, ActualText = "no sales" }, 2, 1, "\u2013");
            });
            c.Tag(PdfTag.TR, () =>
            {
                Cell(PdfTag.TH, new PdfTagOptions { Scope = PdfHeaderScope.Row }, 0, 2, "Q2");
                Cell(PdfTag.TD, new PdfTagOptions(), 1, 2, "135");
            });
        });
        // A formula is said in words, as a picture is.
        c.Tag(PdfTag.Formula, new PdfTagOptions { Alt = "Growth is 135 divided by 120, minus 1: 12.5 per cent" }, () => c.Text(type.Sans.Regular, 10, 40, 170, "135 / 120 \u2212 1 = 12.5 %"));
        return doc.ToArray();
    }

    /// <summary>Barcode contents worked out by hand: the check digit of a carton, and a Code 128 symbol as numbers.</summary>
    public static string Codes()
    {
        int[] values = [Code128.StartB, .. Code128.EncodeSetB("Arkki")];
        return $"carton {Itf14.WithCheckDigit("1643820041730")}; Code 128 values {string.Join(" ", values)}, check {Code128.CheckValue(values)}\n";
    }
}
