using System.IO.Compression;
using Arkki.Pdf;
using Arkki.Pdf.Barcodes;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Paragraphs, tables, rows, lists and fields set from right to left, and documents that are not, which stay as they were.</summary>
internal static class RightToLeftLayoutTests
{
    private const double Wide = 400, Margin = 20, Right = Wide - Margin;

    private static byte[] Bytes(string name) => File.ReadAllBytes(Path.Combine(TestData.Root, "samples", "fonts", name + ".ttf"));

    private static byte[] Make(Func<TextStyle, Element> content, TextDirection direction = TextDirection.RightToLeft, bool tagged = false)
    {
        var doc = new PdfDocument { Compression = CompressionLevel.NoCompression, Tagged = tagged, Language = "he", Info = { Title = "t", CreationDate = TestData.Date } };
        var family = new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)) { Fallbacks = [new FontFamily(doc.AddFont(Bytes("IBMPlexSansArabic-Regular")), doc.AddFont(Bytes("IBMPlexSansArabic-SemiBold")))] };
        Flow(content(new TextStyle(family, 10)), direction).RenderTo(doc);
        return doc.ToArray();
    }

    private static FlowDocument Flow(Element content, TextDirection direction) =>
        new() { Direction = direction, PageWidth = Wide, PageHeight = 500, Margins = new Margins(Margin, Margin, Margin, Margin), Content = content };

    private static PdfReader Read(Func<TextStyle, Element> content, TextDirection direction = TextDirection.RightToLeft, bool tagged = false) => PdfReader.Open(Make(content, direction, tagged));

    private static PdfBox Box(PdfReader reader, string text) => reader.SearchText(0, text) is [var one, ..] ? one.Boxes[0] : throw new InvalidOperationException($"'{text}' is not on the page: {reader.ExtractText(0)}");

    public static void Run()
    {
        Paragraphs();
        ReadByOthers();
        Lines();
        Mixed();
        Containers();
        Tables();
        Reports();
        Templates();
        BadArguments();
    }

    /// <summary>
    /// The glyphs of a stretch from right to left stand in the file in the order they are drawn, from the left. A reader
    /// has to turn them back to the order they are read in, as Arkki's own does; this asks one that Arkki did not write.
    /// </summary>
    private static void ReadByOthers()
    {
        const string Hebrew = "שלום עולם", Arabic = "مرحبا بالعالم";
        foreach (bool tagged in (bool[])[false, true])
        {
            byte[] pdf = Make(s => new Column(new TextBlock(Hebrew, s), new TextBlock(Arabic, s), new TextBlock("Total 120 שקל", s)), tagged: tagged);
            if (External.PopplerText(pdf) is not { } text) continue;
            // Marks that only steer the direction are no part of the words.
            string words = string.Concat(text.Where(c => c is not ('\u200E' or '\u200F' or '\u202A' or '\u202B' or '\u202C' or '\u2066' or '\u2067' or '\u2069')));
            string name = tagged ? "tagged" : "plain";
            Check($"poppler reads Hebrew in the order it is read in ({name})", words.Contains(Hebrew, StringComparison.Ordinal), text);
            Check($"poppler reads Arabic in the order it is read in ({name})", words.Contains(Arabic, StringComparison.Ordinal), text);
            Check($"poppler keeps the number and the Latin word as they are ({name})", words.Contains("120", StringComparison.Ordinal) && words.Contains("Total", StringComparison.Ordinal), text);
        }
    }

    private static void Paragraphs()
    {
        PdfReader auto = Read(s => new Column(new TextBlock("שלום (עולם)", s), new TextBlock("Hello שלום.", s), new TextBlock("שלום abc.", s, HAlign.Right)), TextDirection.Auto);
        Close("without a direction a paragraph stays at the left", Margin, Box(auto, "(עולם)").X, 0.5);
        Check("and runs the way of its first letter", Box(auto, "שלום (").X > Box(auto, "עולם").X && Box(auto, "Hello").X < Box(auto, "שלום.").X);
        Check("its full stop stands at its end", Box(auto, "abc.") is var end && Math.Abs(end.X + end.Width - (Right - Box(auto, "שלום abc").Width + Box(auto, "abc").Width)) < 12, end.ToString());

        PdfReader right = Read(s => new Column(new TextBlock("שלום", s), new TextBlock("לכם", s, HAlign.Right), new TextBlock("Plain", s), new TextBlock("אמצע", s, HAlign.Center), new TextBlock("Left.", s) { Direction = TextDirection.LeftToRight }));
        Close("from right to left a line starts at the right", Right, Box(right, "שלום").Right, 0.5);
        Close("and HAlign.Right is where it ends", Margin, Box(right, "לכם").X, 0.5);
        Close("Latin letters start at the right too", Right, Box(right, "Plain").Right, 0.5);
        PdfBox middle = Box(right, "אמצע");
        Close("the middle stays the middle", Wide / 2, middle.X + middle.Width / 2, 0.5);
        // The full stop of text that runs from right to left is left of it; here it does not.
        PdfBox stop = Read(s => new TextBlock("Left.", s) { Direction = TextDirection.LeftToRight }).ExtractTextRuns(0) is [var only] ? new PdfBox(only.X, only.Y, only.Width, only.Height) : default;
        Close("a paragraph keeps a direction of its own", Right, stop.Right, 0.5);

        PdfReader inner = Read(s => new Column(new TextBlock("שלום", s), new TextBlock("Inside", s).Direction(TextDirection.LeftToRight), new TextBlock("אחרי", s)));
        Close("an element inside is turned back", Margin, Box(inner, "Inside").X, 0.5);
        Close("and what follows is not", Right, Box(inner, "אחרי").Right, 0.5);
    }

    private static void Lines()
    {
        const string Long = "זהו משפט ארוך בעברית עם מספרים כמו 1234.50 ועם מילים באנגלית like these words here ואחריהן עוד הרבה מילים בעברית כדי שהפסקה תתפרס על פני כמה שורות מלאות (כולל סוגריים) עד לסופה.";
        foreach (bool tagged in new[] { false, true })
        {
            foreach (HAlign align in new[] { HAlign.Left, HAlign.Justify })
            {
                PdfReader reader = Read(s => new TextBlock(Long, s, align).Padding(0, 0, 150, 0), tagged: tagged);
                Equal($"a paragraph of many lines reads as it was written ({align}, tagged {tagged})", Long, reader.ExtractText(0).Replace('\n', ' '));
                IReadOnlyList<PdfTextLine> lines = reader.GetTextLines(0);
                Check("every line starts at the right", lines.Count > 4 && lines.All(l => Math.Abs(l.Box.Right - Right) < 0.5));
                // The padding of 150 points at the end is on the left here.
                Check($"{align}: the lines end {(align == HAlign.Justify ? "together" : "where they end")}", lines.SkipLast(1).All(l => Math.Abs(l.Box.X - 170) < 0.5) == (align == HAlign.Justify), string.Join(' ', lines.Select(l => l.Box.X)));
            }
        }

        PdfReader tab = Read(s => new TextBlock("סכום\t250.00\tEUR", s) { TabStops = [new TabStop(200, TabAlign.Right, "."), new TabStop(240)] });
        Close("a right-aligned stop is measured from the right", Right - 200, Box(tab, "250.00").X, 0.5);
        Close("and a left-aligned one", Right - 240, Box(tab, "EUR").Right, 0.5);

        byte[] linked = Make(s => new TextBlock([new TextSpan("ראו ", s), new TextSpan("example שלנו", s) { Link = new Uri("https://example.com") }, new TextSpan(" היום", s)]));
        IReadOnlyList<PdfAnnotationInfo> links = [.. PdfReader.Open(linked).GetAnnotations(0)];
        PdfBox word = Box(PdfReader.Open(linked), "example");
        Check("a link over both directions is one area", links.Count == 1 && links[0].Bounds.X < word.X && Math.Abs(links[0].Bounds.Right - word.Right) < 0.5, string.Join(' ', links.Select(l => l.Bounds)));

        // A word that is divided gets its hyphen at the left.
        PdfReader divided = Read(s => new TextBlock("אבגדהוז\u00ADחטיכלמנ", s).Padding(0, 0, 310, 0));
        Check("a divided word", divided.GetTextLines(0) is [{ Text: "אבגדהוז-" }, { Text: "חטיכלמנ" }], divided.ExtractText(0));

        // Bold in the middle, and a fallback font: the pieces take their places.
        PdfReader pieces = Read(s => new TextBlock([new TextSpan("אחת ", s), new TextSpan("שתיים ", s with { Bold = true, Kerning = true }), new TextSpan("مرحبا ", s with { Underline = true }), new TextSpan("ארבע", s)]));
        Equal("several styles and fonts", "אחת שתיים مرحبا ארבע", pieces.ExtractText(0));
    }

    /// <summary>
    /// Sentences with what business documents have in them: product codes, amounts, percentages, dates, addresses. Each
    /// is set as the Unicode Bidirectional Algorithm says, which python-bidi was asked about when the test was written,
    /// and is read back as it was written.
    /// </summary>
    private static void Mixed()
    {
        // Each with some of its pieces as they are seen from the left.
        (string Text, string[] Seen)[] sentences =
        [
            ("المنتج ABC-123/45 متوفر في المخزون", ["المخزون", "متوفر", "ABC-123/45", "المنتج"]),
            ("رقم القطعة X200 Pro (نسخة 2.1) متوفر", ["متوفر", "2.1", "نسخة", "X200 Pro", "القطعة"]),
            // After Arabic letters a number is an Arabic number, whatever its digits: its signs stand at its other side.
            ("الخصم 15% على الطلب", ["على", "%", "15", "الخصم"]),
            ("الخصم ١٥٪ على الطلب", ["على", "٪", "١٥", "الخصم"]),
            ("المبلغ $1,250.00 مستحق", ["مستحق", "1,250.00", "$", "المبلغ"]),
            ("درجة الحرارة -5 إلى +10", ["10", "+", "إلى", "5", "-", "الحرارة"]),
            ("الصفحات 10-20 من الكتاب", ["من", "20", "10", "الصفحات"]),
            ("التاريخ 2026-12-28 والوقت 14:30", ["14:30", "والوقت", "28", "12", "2026", "التاريخ"]),
            ("التاريخ 28/12/2026 مساء", ["مساء", "28/12/2026", "التاريخ"]),
            ("قیمت ۱۲٬۳۴۵٫۶۷ ریال است", ["است", "ریال", "۱۲٬۳۴۵٫۶۷", "قیمت"]),
            ("یہ اردو ہے، قیمت ۴۵۶۷ روپے", ["روپے", "۴۵۶۷", "قیمت", "اردو"]),
            ("البريد name@example.com للتواصل", ["للتواصل", "name@example.com", "البريد"]),
            ("الموقع https://example.com/path?q=1 للمزيد", ["للمزيد", "https://example.com/path?q=1", "الموقع"]),
            ("الطلب رقم (PO-2026/0042) تم شحنه.", ["شحنه", "PO-2026/0042", "رقم", "الطلب"]),
            ("نموذج C++ و C# و .NET", ["NET", "C#", "C++", "نموذج"]),
            // In Hebrew a number keeps its signs, and its digits their order.
            ("המוצר ABC-123/45 נמצא במלאי", ["במלאי", "נמצא", "ABC-123/45", "המוצר"]),
            ("התאריך 28.12.2026 בשעה 14:30", ["14:30", "בשעה", "28.12.2026", "התאריך"]),
            ("סה\"כ לתשלום: 1,234.50 ₪", ["₪", "1,234.50", "לתשלום"]),
            ("מחיר: ₪1,234.50 כולל מע\"מ 17%", ["17%", "כולל", "₪1,234.50", "מחיר"]),
            ("שלום! ABC חדש", ["חדש", "ABC", "שלום"]),
            ("חדש, (R2). X200, מחיר", ["מחיר", "X200", "R2", "חדש"]),
            ("דגם Max (item) חדש", ["חדש", "Max (item)", "דגם"]),
            ("קוד A-1/B-2, (12); מחיר", ["מחיר", "A-1/B-2, (12)", "קוד"]),
            // What is put between U+2066 and U+2069 is set by itself, from left to right.
            ("טלפון \u2066+358 40 123 4567\u2069 בעבודה", ["בעבודה", "+358 40 123 4567", "טלפון"]),
        ];
        foreach ((string text, string[] seen) in sentences)
        {
            PdfReader reader = Read(s => new TextBlock(text, s));
            string written = string.Concat(text.Where(c => c is not ('\u2066' or '\u2069')));
            Equal($"'{written}' is read back as it was written", written, reader.ExtractText(0));
            double[] at = [.. seen.Select(piece => Box(reader, piece).X)];
            Check($"'{written}' is set as the algorithm says", at.Zip(at.Skip(1)).All(pair => pair.First < pair.Second), string.Join(' ', at.Select(x => Math.Round(x))));
            Equal($"'{written}' is found", 1, reader.SearchText(written).Count);
        }

        // The same holds in a paragraph of several lines, whichever way it is aligned: every line is a part of one paragraph.
        string paragraph = string.Join(' ', sentences.Take(9).Select(s => s.Text));
        foreach (HAlign align in new[] { HAlign.Left, HAlign.Justify })
            Equal($"sentences in one paragraph ({align})", paragraph, Read(s => new TextBlock(paragraph, s, align)).ExtractText(0).Replace('\n', ' '));
    }

    private static void Containers()
    {
        PdfReader row = Read(s => new Row { Spacing = 10 }.Add(Len.Pt(100), new TextBlock("אחת", s)).Add(Len.Star(), new TextBlock("שתיים", s)).Add(Len.Pt(60), new TextBlock("שלוש", s)));
        Equal("the first item of a row is the rightmost", (Right, Right - 110, Margin + 60), (Math.Round(Box(row, "אחת").Right), Math.Round(Box(row, "שתיים").Right), Math.Round(Box(row, "שלוש").Right)));

        PdfReader list = Read(s => new ListBlock(s, ListMarker.Number, 20).Add("ראשון").Add(new ListBlock(s, ListMarker.Number, 20).Add("פנימי")));
        PdfBox first = Box(list, "ראשון"), nested = Box(list, "פנימי");
        Equal("a list is indented from the right", (Right - 20, Right - 40), (Math.Round(first.Right), Math.Round(nested.Right)));
        Check("its marker stands right of the text, with its point on the left", list.ExtractTextRuns(0).Any(r => r.Text.Contains('1') && r.Box.X > first.Right) && list.GetTextLines(0)[0].Text == "1. ראשון", $"{list.GetTextLines(0)[0].Text} {first} {string.Join(" | ", list.ExtractTextRuns(0).Select(r => $"{r.Text} {r.Box}"))}");

        PdfReader form = Read(s => new Column(new TextField("a") { Label = new TextBlock("שם", s) }, new CheckBoxField("b") { Label = new TextBlock("מאשר", s) }));
        PdfBox box = form.GetAnnotations(0).Last(a => a.Subtype == "Widget").Bounds;
        Check("a check box stands right of its label", box.X >= Box(form, "מאשר").Right, $"{box} {Box(form, "מאשר")}");

        PdfReader code = Read(s => new BarcodeBox(new QrCode(), "x", 50, 50), TextDirection.RightToLeft);
        Check("a barcode starts at the right", code.PageCount == 1);
        LayoutReport places = Flow(new Column(new BarcodeBox(new QrCode(), "x", 50, 50), new BarcodeBox(new QrCode(), "x", 50, 50, HAlign.Right)), TextDirection.RightToLeft).Diagnose();
        double[] at = [.. places.Pages[0].Elements.Where(e => e.Element == "barcode").Select(e => e.X)];
        Equal("a barcode starts at the right, and ends at the left", (Right - 50, Margin), (at[0], at[1]));
    }

    private static void Tables()
    {
        static Element Table(TextStyle s)
        {
            var t = new Table([new(Len.Star()), new(Len.Pt(80)), new(Len.Pt(90)) { DecimalSeparator = '.' }])
            {
                Header = [new TextBlock("תיאור", s), new TextBlock("כמות", s, HAlign.Right), new TextBlock("סכום", s, HAlign.Right)], CellPaddingX = 5,
            };
            t.AddRow(new TextBlock("שולחן", s), new TextBlock("6", s, HAlign.Right), new TextBlock("1 250.00", s));
            t.AddRow(new TextBlock("כיסא", s), new TextBlock("12", s, HAlign.Right), new TextBlock("99.5", s));
            t.AddRow(new TextBlock("סך הכול", s, HAlign.Right).SpanColumns(2).CellFill(Color.Gray(0.9)), new TextBlock("1 349.5", s));
            return t;
        }
        PdfReader reader = Read(Table);
        PdfBox what = Box(reader, "שולחן"), many = Box(reader, "6"), sum = Box(reader, "1 250.00"), small = Box(reader, "99.5"), head = Box(reader, "סכום");
        Close("the first column is the rightmost", Right - 5, what.Right, 0.5);
        Close("a column that ends at the right ends at the left", Margin + 90 + 5, many.X, 0.5);
        Close("numbers with decimals stand at the left, under their header", head.X, sum.X, 0.5);
        double Point(PdfBox box, string text) => box.X + PointAt(text, 10);
        Close("and still line up on the separator", Point(sum, "1 250"), Point(small, "99"), 0.2);
        Equal("a row is read from its first cell", "שולחן 6 1 250.00", reader.GetTextLines(0)[1].Text);

        ElementBox[] cells = [.. Flow(Table(new TextStyle(Family(), 10)), TextDirection.RightToLeft).Diagnose().Pages[0].Elements.Where(e => e.Element.Contains("סך"))];
        Check("a report has the cell where it is drawn", cells is [{ X: var x, Width: var w }] && Math.Abs(x - (Margin + 95)) < 0.01 && Math.Abs(x + w - (Right - 5)) < 0.01, string.Join(' ', cells.Select(c => $"{c.X} {c.Width}")));

        // Cells over several rows, stripes and rules: the picture is the mirror image of the same table from left to right.
        static Element Spanning(TextStyle s)
        {
            var t = new Table([new(Len.Pt(60)), new(Len.Star()), new(Len.Pt(80))]) { Stripes = new RowStripes(Color.White, Color.Gray(0.9)) };
            var rule = new RowStyle { RuleBelow = Color.Black };
            t.AddRow(rule, new TextBlock("א", s).SpanRows(3), new TextBlock("ב", s), new TextBlock("ג", s));
            t.AddRow(rule, new TextBlock("ד", s), new TextBlock("ה", s));
            t.AddRow(rule, new TextBlock("ו", s), new TextBlock("ז", s));
            return t;
        }
        var left = Rectangles(Make(Spanning, TextDirection.LeftToRight)).Select(r => (Math.Round(Wide - r.X - r.Width, 2), r.Y, r.Width, r.Height)).Order();
        var mirrored = Rectangles(Make(Spanning)).Order();
        Check("fills and rules are mirrored", left.Any() && left.SequenceEqual(mirrored), string.Join(' ', mirrored));
    }

    private static FontFamily Family()
    {
        var doc = new PdfDocument();
        return new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold));
    }

    private static double PointAt(string whole, double size) => Family().Regular.Width(whole, size);

    private static List<(double X, double Y, double Width, double Height)> Rectangles(byte[] pdf) =>
        [.. System.Text.RegularExpressions.Regex.Matches(System.Text.Encoding.Latin1.GetString(pdf), @"([\d.]+) ([\d.]+) ([\d.]+) ([\d.]+) re f").Select(m =>
        {
            double N(int i) => Math.Round(double.Parse(m.Groups[i].Value, System.Globalization.CultureInfo.InvariantCulture), 2);
            return (N(1), N(2), N(3), N(4));
        })];

    private static void Reports()
    {
        static Element Content(TextStyle s) => new Column(new Row().Add(Len.Pt(100), new TextBlock("אחת", s)).Add(Len.Star(), new TextBlock("שתיים", s)), new ListBlock(s).Add("שלוש")).Direction(TextDirection.RightToLeft).Space(4);
        LayoutReport report = Flow(Content(new TextStyle(Family(), 10)), TextDirection.Auto).Diagnose();
        ElementBox one = report.Pages[0].Elements.Single(e => e.Element.Contains("אחת"));
        Equal("the report follows a direction set inside", (Right - 100, 100.0), (one.X, one.Width));
        Check("the wrapper has no name of its own there", report.Pages[0].Elements.All(e => !e.Element.Contains("Directed")));

        // A paragraph over a page break goes on in its direction, and so does what is wrapped.
        string text = string.Join(' ', Enumerable.Range(0, 900).Select(i => i % 7 == 0 ? "abc" : "מילה"));
        PdfReader pages = Read(s => new Column(new TextBlock(text, s)).Direction(TextDirection.RightToLeft), TextDirection.Auto);
        Check("over a page break", pages.PageCount > 1 && Enumerable.Range(0, pages.PageCount).All(p => pages.GetTextLines(p).All(l => Math.Abs(l.Box.Right - Right) < 0.5)));
        Equal("nothing is lost on the way", text, string.Join(' ', Enumerable.Range(0, pages.PageCount).Select(p => pages.ExtractText(p).Replace('\n', ' '))));

        // Plain documents: a direction from left to right changes not one byte.
        static Element Plain(TextStyle s) => new Column(new TextBlock("One two three.", s, HAlign.Justify), new Row().Add(Len.Star(), new TextBlock("a", s)).Add(Len.Star(), new TextBlock("b", s, HAlign.Right)), new ListBlock(s).Add("c"));
        Check("a plain document is the same with the direction said", Make(Plain, TextDirection.Auto).AsSpan().SequenceEqual(Make(Plain, TextDirection.LeftToRight)));
    }

    private static void Templates()
    {
        const string Json = """
            {"version": 1, "direction": "rightToLeft", "styles": {"body": {"font": "sans", "size": 10}},
             "content": {"type": "column", "children": [
                {"type": "text", "text": "שלום", "style": "body"},
                {"type": "text", "text": "One.", "style": "body", "direction": "leftToRight"},
                {"type": "directed", "direction": "leftToRight", "spaceBefore": 5, "child": {"type": "text", "text": "Inside", "style": "body"}}]}}
            """;
        var doc = new PdfDocument();
        TemplateResources resources = new TemplateResources().AddFont("sans", new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)));
        FlowDocument flow = DocumentTemplate.Parse(Json).Bind(resources, new TemplateData());
        flow.RenderTo(doc);
        PdfReader reader = PdfReader.Open(doc.ToArray());
        PdfBox hello = Box(reader, "שלום"), inside = Box(reader, "Inside");
        Check("a template has a direction", hello.Right > flow.PageWidth - flow.Margins.Right - 1 && Math.Abs(inside.X - flow.Margins.Left) < 1, $"{hello} {inside}");
        string written = DocumentTemplate.From(flow, resources).ToJson();
        Check("and writes it", written.Contains("\"direction\"") && written.Contains("\"directed\"") && DocumentTemplate.From(DocumentTemplate.Parse(written).Bind(resources, new TemplateData()), resources).ToJson() == written, written);
    }

    private static void BadArguments()
    {
        var spacer = new Spacer(1);
        Throws<ArgumentOutOfRangeException>("Directed needs a direction", () => spacer.Direction(TextDirection.Auto));
        Throws<ArgumentNullException>("Directed needs an element", () => new Directed(null!, TextDirection.RightToLeft));
        Throws<ArgumentOutOfRangeException>("no such direction for a paragraph", () => new TextBlock("a", new TextStyle(Family())) { Direction = (TextDirection)7 });
        Throws<ArgumentOutOfRangeException>("no such direction for a document", () => new FlowDocument { Content = spacer, Direction = (TextDirection)7 });
    }
}
