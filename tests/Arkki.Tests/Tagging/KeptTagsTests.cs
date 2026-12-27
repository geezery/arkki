using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;
using static Arkki.Tests.HandMadePdf;

namespace Arkki.Tests;

/// <summary>The tags of opened files: kept through editing, merging, splitting, stamping, flattening and redaction.</summary>
internal static class KeptTagsTests
{
    public static void Run()
    {
        Opened();
        Pages();
        Merged();
        Stamped();
        Flattened();
        Redacted();
        RedactedForms();
        RedactedWithoutAPage();
        RedactedThroughForms();
        NamesClash();
        FromOthers();
        Hostile();
        Untagged();
    }

    /// <summary>Three pages: a heading, a paragraph with a link, a table over a page break, a figure.</summary>
    private static byte[] Report(string title = "Report", string language = "en")
    {
        var doc = new PdfDocument { Tagged = true, Language = language, Info = { Title = title, CreationDate = TestData.Date } };
        var body = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
        PdfFont font = doc.AddFont(TestData.Regular);
        PdfCanvas a = doc.AddPage(300, 300).Canvas;
        a.Text(font, 14, 20, 30, title, PdfTag.H1);
        a.Text(font, 10, 20, 60, "Account FI21 1234", PdfTag.P);
        a.Page.AddLink(20, 80, 100, 12, new Uri("https://example.com/"));
        PdfCanvas b = doc.AddPage(300, 300).Canvas;
        b.Tag(PdfTag.Table, () =>
        {
            b.Tag(PdfTag.TR, () => { b.Text(font, 10, 20, 30, "Name", PdfTag.TH); b.Text(font, 10, 120, 30, "Salary", PdfTag.TH); });
            b.Tag(PdfTag.TR, () => { b.Text(font, 10, 20, 50, "Maija", PdfTag.TD); b.Text(font, 10, 120, 50, "4500", PdfTag.TD); });
        });
        PdfCanvas c = doc.AddPage(300, 300).Canvas;
        c.Tag(PdfTag.Figure, "A chart of the salary 4500", () => c.FillRect(20, 20, 50, 50));
        c.Text(font, 10, 20, 100, "The end", PdfTag.P);
        return doc.ToArray();
    }

    private const string First = "H1'Report' P'Account FI21 1234' Link@Link[Alt https://example.com/]", Second = "Table(TR(TH'Name'[Scope Column] TH'Salary'[Scope Column]) TR(TD'Maija' TD'4500'))",
        Third = "Figure''[Alt A chart of the salary 4500] P'The end'";

    private static StructureDump Same(string name, byte[] pdf, string expected)
    {
        var dump = new StructureDump(pdf);
        Equal($"kept tags, {name}: the structure and the pages agree", "", string.Join("; ", dump.Problems));
        Equal($"kept tags, {name}", expected, dump.Text);
        External.QpdfClean("kept tags " + name, pdf);
        return dump;
    }

    private static void Opened()
    {
        byte[] source = Report();
        Equal("the source is as the tests expect", $"{First} {Second} {Third}", new StructureDump(source).Text);
        PdfDocument doc = PdfDocument.Open(source);
        doc.Info.Title = "Changed";
        byte[] saved = doc.ToArray();
        Same("opened and saved", saved, $"{First} {Second} {Third}");
        Check("and the same bytes each time", saved.AsSpan().SequenceEqual(doc.ToArray()));
        Same("and once more", PdfDocument.Open(saved).ToArray(), $"{First} {Second} {Third}");
        Check("the document says it is tagged", MarkInfo(saved) == "true");
    }

    private static string MarkInfo(byte[] pdf)
    {
        PdfReader r = PdfReader.Open(pdf);
        if (r.Resolve(r.Catalog!.Get("MarkInfo")) is not PdfDict mark) return "none";
        return (mark.Get("Marked") is PdfBool { Value: true } ? "true" : "false") + (mark.Get("Suspects") is PdfBool { Value: true } ? " with doubts" : "");
    }

    private static void Pages()
    {
        byte[] source = Report();
        Same("the second page", PdfDocument.ExtractPages(source, 1).ToArray(), Second);
        StructureDump d = Same("two pages in another order", PdfDocument.ExtractPages(source, 2, 0).ToArray(), $"{Third} {First}");
        Check("nothing of the page left out", !d.Text.Contains("Maija"));
        IReadOnlyList<PdfDocument> split = PdfDocument.Split(source);
        Equal("a split file has the tags of its page", $"{First}|{Second}|{Third}", string.Join("|", split.Select(s => new StructureDump(s.ToArray()).Text)));
        d = Same("a page twice", PdfDocument.ExtractPages(source, 1, 1).ToArray(), $"Document({Second})[Lang en] Document({Second})[Lang en]");
        PdfDocument doc = PdfDocument.Open(source);
        doc.RemovePageAt(0);
        Same("a page removed", doc.ToArray(), $"{Second} {Third}");
    }

    private static void Merged()
    {
        byte[] merged = PdfDocument.Merge([Report(), Report("Raportti", "fi")]).ToArray();
        StructureDump d = Same("merged", merged, $"Document({First} {Second} {Third})[Lang en] Document({First.Replace("Report", "Raportti")} {Second} {Third})[Lang fi]");
        Equal("a merged document of tagged files is tagged", "true", MarkInfo(merged));
        PdfDocument mixed = PdfDocument.Merge([Report(), TestData.Pdf("arkki-2pages")]);
        byte[] pdf = mixed.ToArray();
        Equal("one with a file without tags says that it is not known to be whole", "true with doubts", MarkInfo(pdf));
        PdfReader r = PdfReader.Open(pdf);
        Check("and the untagged page has no key", r.Pages[3].Dict.Get("StructParents") is null && r.Pages[0].Dict.Get("StructParents") is not null);
        External.QpdfClean("a tagged file merged with one without", pdf);
    }

    private static void Stamped()
    {
        PdfDocument doc = PdfDocument.Open(Report());
        PdfFont font = doc.AddFont(TestData.Regular);
        foreach (PdfPage page in doc.Pages) page.Canvas.Text(font, 8, 20, 290, "COPY");
        StructureDump d = Same("a stamp", doc.ToArray(), $"{First} {Second} {Third}");
        Equal("a stamp is decoration", "COPY|COPY|COPY", string.Join("|", d.Artifacts));

        // With Tagged set, what is drawn is tagged too, also on the pages that were there.
        doc = PdfDocument.Open(Report());
        doc.Tagged = true;
        font = doc.AddFont(TestData.Regular);
        doc.Pages[0].Canvas.Text(font, 10, 20, 200, "Added note", PdfTag.P);
        doc.Pages[0].Canvas.Text(font, 8, 20, 290, "stamp");
        doc.AddPage(300, 300).Canvas.Text(font, 10, 20, 30, "New page", PdfTag.P);
        d = Same("tagged drawing on an opened file", doc.ToArray(), $"Document({First} {Second} {Third}) P'Added note' P'New page'");
        Equal("a new tag's page and number are its own", "true", MarkInfo(doc.ToArray()));
        Equal("what has no tag is decoration", "stamp", d.Artifacts[0]);

        var untagged = PdfDocument.Open(TestData.Pdf("arkki-2pages"));
        untagged.Tagged = true;
        Throws<InvalidOperationException>("a file without tags cannot be saved as a tagged one", () => untagged.ToArray());
    }

    private static void Flattened()
    {
        var doc = new PdfDocument { Tagged = true, Language = "en", Info = { Title = "Form", CreationDate = TestData.Date } };
        PdfFont font = doc.AddFont(TestData.Regular);
        PdfPage page = doc.AddPage(300, 300);
        page.Canvas.Text(font, 10, 20, 30, "Name", PdfTag.P);
        page.AddTextField("name", 80, 20, 100, 16, "Maija").Description = "Your name";
        page.AddCheckBox("ok", 20, 60, 12, isChecked: true);
        page.AddTextField("left", 80, 90, 100, 16, "stays");
        PdfDocument open = PdfDocument.Open(doc.ToArray());
        open.Form.Flatten("name");
        open.Form.Flatten("ok");
        byte[] pdf = open.ToArray();
        StructureDump d = Same("flattened fields", pdf, "P'Name' Form''[Role tv Desc ] Form''[Role cb checked on] Form@Widget");
        Check("the description of the field is its element's", Encoding.Latin1.GetString(pdf).Contains("/Desc <"));
        Equal("the text is still there", true, PdfReader.Open(pdf).ExtractText().Contains("Maija"));
    }

    private static void Redacted()
    {
        PdfRedactionResult result = PdfRedactor.Redact(Report(), p => p.Text("4500"));
        StructureDump d = Same("redacted", result.Pdf, $"{First} Table(TR(TH'Name'[Scope Column] TH'Salary'[Scope Column]) TR(TD'Maija' TD)) Figure'' P'The end'");
        Check("the structure tree is not reported as removed", !result.RemovedFromDocument.Contains("Structure tree"));
        string raw = Encoding.Latin1.GetString(result.Pdf);
        Check("the picture's description, which said the text, is gone", !raw.Contains(Hex("4500")) && !raw.Contains("4500"));

        result = PdfRedactor.Redact(Report(), p => p.Text("1234"));
        d = Same("part of a paragraph", result.Pdf, $"H1'Report' P'Account FI21 ' Link@Link[Alt https://example.com/] {Second} {Third}");

        result = PdfRedactor.Redact(Report(), p => p.Area(0, new PdfBox(0, 45, 300, 60)));
        d = Same("a paragraph and a link", result.Pdf, $"H1'Report' {Second} {Third}");

        result = PdfRedactor.Redact(Report(), p => p.Area(2, new PdfBox(30, 30, 10, 10)));
        d = Same("part of a picture", result.Pdf, $"{First} {Second} Figure'' P'The end'");

        result = PdfRedactor.Redact(Report(), p => p.Area(1, new PdfBox(0, 0, 300, 300)));
        d = Same("a whole table", result.Pdf, $"{First} {Third}");
        Check("redaction is deterministic with tags", result.Pdf.AsSpan().SequenceEqual(PdfRedactor.Redact(Report(), p => p.Area(1, new PdfBox(0, 0, 300, 300))).Pdf));
    }

    private static string Hex(string text) => Convert.ToHexString(Encoding.BigEndianUnicode.GetBytes(text));

    /// <summary>A file with tags of another maker's kind: a role map, classes, ids, a form with content of its own and named properties.</summary>
    private static byte[] Other(string role = "P", string size = "12", string formText = "secret") => Build([
        "<< /Type /Catalog /Pages 2 0 R /MarkInfo << /Marked true >> /StructTreeRoot 5 0 R /Lang (en) >>",
        "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
        "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 300 300] /StructParents 7 /Contents 4 0 R /Resources << /Font << /F 14 0 R >> /XObject << /X 13 0 R >> /Properties << /M0 << /MCID 0 >> >> >> >>",
        Stream("", "/Para /M0 BDC BT /F 10 Tf 20 200 Td (hello) Tj ET EMC /X Do"),
        $"<< /Type /StructTreeRoot /K [6 0 R] /RoleMap << /Para /{role} >> /ClassMap << /C1 << /O /Layout /StartIndent {size} >> >> /ParentTree 12 0 R /IDTree << /Names [(id1) 7 0 R] >> >>",
        "<< /Type /StructElem /S /Sect /P 5 0 R /K [7 0 R 8 0 R] /T (All of secret) >>",
        "<< /Type /StructElem /S /Para /P 6 0 R /Pg 3 0 R /K 0 /C /C1 /ID (id1) /Alt (greeting) >>",
        "<< /Type /StructElem /S /Para /P 6 0 R /Pg 3 0 R /K << /Type /MCR /Stm 13 0 R /MCID 0 >> /ActualText (said) /A << /O /Table /Headers [(id1)] >> >>",
        "null", "null", "null",
        "<< /Nums [7 [7 0 R] 9 [8 0 R]] >>",
        Stream("/Type /XObject /Subtype /Form /BBox [0 0 300 300] /StructParents 9 /Resources << /Font << /F 14 0 R >> >> ", $"/P << /MCID 0 >> BDC BT /F 10 Tf 20 100 Td ({formText}) Tj ET EMC"),
        RedactionTextTests.Widths(),
    ]);


    private static void FromOthers()
    {
        byte[] pdf = PdfDocument.Open(Other()).ToArray();
        PdfReader r = PdfReader.Open(pdf);
        SourceStructure s = r.Structure!;
        var sect = s.Tops.Single();
        Equal("a tree without a Document stays as it was", "Sect: Para(P) Para(P)", $"{sect.Type}: " + string.Join(" ", sect.Kids.Select(k => $"{k.Element!.Type}({s.Role(k.Element.Type)})")));
        var form = sect.Kids[1].Element!;
        var stream = (PdfStream)r.GetObject(form.Kids.Single().Number)!;
        var numbers = NameTree.ReadNumbers(r, s.Root.Get("ParentTree")).ToDictionary();
        Check("the content of a form keeps its element, and the parent tree leads back",
            stream.Get("StructParents") is PdfNumber key && r.Resolve(numbers[key.IntValue]) is PdfArray { Items: [PdfRef back] } && back.Number == form.Number);
        PdfDict para = sect.Kids[0].Element!.Dict;
        Check("texts, class and id come along", para.Get("Alt") is PdfString && r.Resolve(para.Get("C")) is PdfArray { Items: [PdfName { Encoded: "C1" }] } && para.Get("ID") is PdfString
            && (r.Resolve(s.Root.Get("ClassMap")) as PdfDict)?.Get("C1") is not null && s.Root.Get("IDTree") is not null);
        External.QpdfClean("another maker's tags", pdf);
    }

    /// <summary>An element whose content cannot be found, in a file that is not sound: a redaction cannot tell whether its words were removed, so they go.</summary>
    private static void RedactedWithoutAPage()
    {
        byte[] pdf = Build(["<< /Type /Catalog /Pages 2 0 R /StructTreeRoot 5 0 R /MarkInfo << /Marked true >> >>", "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 300 300] /Contents 4 0 R /StructParents 0 /Resources << /Font << /F1 << /Type /Font /Subtype /Type1 /BaseFont /Helvetica >> >> >> >>",
            Stream("", "/P << /MCID 0 >> BDC BT /F1 12 Tf 20 250 Td (Public) Tj ET EMC /Span << /MCID 3 >> BDC BT /F1 12 Tf 20 200 Td (John Smith) Tj ET EMC"),
            "<< /Type /StructTreeRoot /K [6 0 R 7 0 R] /ParentTree << /Nums [0 [6 0 R null null 7 0 R]] >> >>",
            "<< /Type /StructElem /S /P /P 5 0 R /Pg 3 0 R /K 0 /ActualText (Open words) >>",
            // No /Pg here or above: the mark cannot be placed on a page.
            "<< /Type /StructElem /S /Span /P 5 0 R /K 3 /ActualText (John Smith) /Alt (John Smith) >>"]);
        PdfRedactionResult result = PdfRedactor.Redact(pdf, p => p.Area(0, new PdfBox(10, 85, 200, 30)));
        PdfReader r = PdfReader.Open(result.Pdf);
        string all = Everything(r);
        Check("the words of an element whose content was not found do not stay", !r.ExtractText(0).Contains("John") && !all.Contains("John"), all);
        Check("the words of an element that lost nothing stay", r.ExtractText(0).Contains("Public") && all.Contains("Open words"), all);
    }

    /// <summary>Content that reaches the page through a form, and words that stand only in the properties of marked content.</summary>
    private static void RedactedThroughForms()
    {
        const string Catalog = "<< /Type /Catalog /Pages 2 0 R /StructTreeRoot 5 0 R /MarkInfo << /Marked true >> >>", Pages = "<< /Type /Pages /Kids [3 0 R] /Count 1 >>";
        const string Font = "/Font << /F1 << /Type /Font /Subtype /Type1 /BaseFont /Helvetica >> >>";

        // A figure that is a form: an area inside what the form fills cuts nothing, and the figure's description could tell what the box covers.
        byte[] figure = Build([Catalog, Pages,
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 300 300] /Contents 4 0 R /StructParents 0 /Resources << /XObject << /Fm1 6 0 R >> >> >>",
            Stream("", "/Figure << /MCID 0 >> BDC /Fm1 Do EMC"),
            "<< /Type /StructTreeRoot /K 7 0 R /ParentTree << /Nums [0 [7 0 R]] >> >>",
            Stream("/Type /XObject /Subtype /Form /BBox [0 0 300 300] /Resources << >>", "0 0 200 200 re f"),
            "<< /Type /StructElem /S /Figure /P 5 0 R /Pg 3 0 R /K 0 /Alt (Signature of John Smith) >>"]);
        PdfReader r = PdfReader.Open(PdfRedactor.Redact(figure, p => p.Area(0, new PdfBox(50, 150, 20, 20))).Pdf);
        Check("a figure painted through a form loses its description under an area", !Everything(r).Contains("John"), Everything(r));

        // A paragraph whose marked content is inside a form, numbered with the page's own: its section's title names what was removed.
        byte[] inForm = Build([Catalog, Pages,
            $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 300 300] /Contents 4 0 R /StructParents 0 /Resources << {Font} /XObject << /Fm1 6 0 R >> >> >>",
            Stream("", "/Fm1 Do /P << /MCID 1 >> BDC BT /F1 12 Tf 20 250 Td (Other) Tj ET EMC"),
            "<< /Type /StructTreeRoot /K 7 0 R /ParentTree << /Nums [0 [8 0 R 9 0 R]] >> >>",
            Stream($"/Type /XObject /Subtype /Form /BBox [0 0 300 300] /Resources << {Font} >>", "/P << /MCID 0 >> BDC BT /F1 12 Tf 20 200 Td (John Smith) Tj ET EMC"),
            "<< /Type /StructElem /S /Sect /P 5 0 R /T (About John Smith) /K [8 0 R 9 0 R] >>",
            "<< /Type /StructElem /S /P /P 7 0 R /Pg 3 0 R /K 0 >>", "<< /Type /StructElem /S /P /P 7 0 R /Pg 3 0 R /K 1 >>"]);
        r = PdfReader.Open(PdfRedactor.Redact(inForm, p => p.Area(0, new PdfBox(10, 85, 200, 30))).Pdf);
        Check("content tagged inside a form: what named it goes with it", !Everything(r).Contains("John") && r.ExtractText(0).Contains("Other"), Everything(r));
        r = PdfReader.Open(PdfRedactor.Redact(inForm, p => p.Area(0, new PdfBox(10, 35, 200, 30))).Pdf);
        Check("content tagged inside a form that lost nothing keeps its element", r.Structure is { } kept && kept.Tops.Single().Kids.Count == 1 && r.ExtractText(0).Contains("John Smith"), Everything(r));

        // Words that only a property of marked content has, on a page that no area touches.
        byte[] inline = Build(["<< /Type /Catalog /Pages 2 0 R >>", "<< /Type /Pages /Kids [3 0 R 5 0 R] /Count 2 >>",
            $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 300 300] /Contents 4 0 R /Resources << {Font} >> >>", Stream("", "BT /F1 12 Tf 20 200 Td (John Smith) Tj ET"),
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 300 300] /Contents 6 0 R /Resources << /Properties << /N << /E (John Smith again) >> >> >> >>",
            Stream("", "/Figure << /Alt (John Smith's signature) >> BDC 0 0 50 50 re f EMC /Span /N BDC 60 0 50 50 re f EMC")]);
        r = PdfReader.Open(PdfRedactor.Redact(inline, p => p.Text("John Smith")).Pdf);
        Check("a marked text in the properties of marked content goes, on any page", !Everything(r).Contains("John") && Everything(r).Contains("0 0 50 50 re"), Everything(r));

        // What the redaction writes itself is not a marked text: the language of an element, and the new ids of headers.
        byte[] language = Build([Catalog, Pages,
            $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 300 300] /Contents 4 0 R /StructParents 0 /Resources << {Font} >> >>",
            Stream("", "/TH << /MCID 0 >> BDC BT /F1 12 Tf 20 250 Td (Name) Tj ET EMC /TD << /MCID 1 >> BDC BT /F1 12 Tf 20 200 Td (Maija) Tj ET EMC"),
            "<< /Type /StructTreeRoot /K 6 0 R /ParentTree << /Nums [0 [8 0 R 9 0 R]] >> >>",
            "<< /Type /StructElem /S /Table /P 5 0 R /Lang (en-US) /K 7 0 R >>", "<< /Type /StructElem /S /TR /P 6 0 R /K [8 0 R 9 0 R] >>",
            "<< /Type /StructElem /S /TH /P 7 0 R /Pg 3 0 R /K 0 /ID (head) /Lang (en-US) >>", "<< /Type /StructElem /S /TD /P 7 0 R /Pg 3 0 R /K 1 /A << /O /Table /Headers [(head)] >> >>"]);
        foreach (string word in (string[])["US", "1"])
        {
            string? refused = null;
            try { PdfRedactor.Redact(language, p => p.Text(word)); }
            catch (InvalidOperationException e) { refused = e.Message; }
            Check($"a redaction of '{word}' is not refused for the language or the ids it wrote itself", refused is null, refused);
        }
    }

    private static void RedactedForms()
    {
        PdfRedactionResult result = PdfRedactor.Redact(Other(), p => p.Text("cret"));
        PdfReader r = PdfReader.Open(result.Pdf);
        SourceStructure s = r.Structure!;
        SourceStructure.Element sect = s.Tops.Single(), para = sect.Kids[0].Element!, form = sect.Kids[1].Element!;
        Check("the section's title goes with what it named, and an untouched text stays", sect.Dict.Get("T") is null && para.Dict.Get("Alt") is PdfString);
        Check("a replacement text goes with part of what it replaced", form.Dict.Get("ActualText") is null);
        var stream = (PdfStream)r.GetObject(form.Kids.Single().Number)!;
        string content = Encoding.Latin1.GetString(r.Decode(stream));
        Check("the tags lead to the form's redacted copy", content.Contains("/MCID 0") && !content.Contains("cret"));
        Check("a file's own type names are not copied", para.Type == "P" && s.Root.Get("RoleMap") is null);
        Check("nothing of the text is left", !Everything(r).Contains("secret"));

        r = PdfReader.Open(PdfRedactor.Redact(Other(), p => p.Area(0, new PdfBox(0, 150, 300, 100))).Pdf);
        Check("an element whose content went whole is gone", r.Structure!.Tops.Single().Kids.Count == 1 && !Everything(r).Contains("said") && !Everything(r).Contains("secret"));
    }

    /// <summary>Every string and decoded stream of a file.</summary>
    private static string Everything(PdfReader r)
    {
        var b = new StringBuilder();
        for (int i = 1; i < 500; i++) Add(r.GetObject(i), 0);
        return b.ToString();
        void Add(PdfValue? v, int depth)
        {
            if (depth > 20) return;
            if (v is PdfString s) b.Append(Encoding.Latin1.GetString(s.Bytes)).Append('\n');
            else if (v is PdfArray a) foreach (PdfValue i in a.Items) Add(i, depth + 1);
            else if (v is PdfDict d)
            {
                foreach (var e in d.Entries) Add(e.Value, depth + 1);
                if (v is PdfStream t && t.Get("Subtype") is not PdfName { Encoded: "Image" }) b.Append(Encoding.Latin1.GetString(r.Decode(t))).Append('\n');
            }
        }
    }

    private static void NamesClash()
    {
        PdfReader r = PdfReader.Open(PdfDocument.Merge([Other(), Other(role: "H1", size: "24", formText: "other")]).ToArray());
        SourceStructure s = r.Structure!;
        SourceStructure.Element one = s.Tops[0].Kids[0].Element!, two = s.Tops[0].Kids[1].Element!;
        string Roles(SourceStructure.Element e) => s.Role(e.Kids[0].Element!.Type);
        Equal("a name two files use for different things means what each meant", "P H1", $"{Roles(one)} {Roles(two)}");
        string Class(SourceStructure.Element e) => ((PdfNumber)((PdfDict)r.Resolve(((PdfDict)r.Resolve(s.Root.Get("ClassMap"))!).Get(((PdfName)((PdfArray)r.Resolve(e.Kids[0].Element!.Dict.Get("C"))!).Items[0]).Encoded))!).Get("StartIndent")!).Text;
        Equal("a class too", "12 24", $"{Class(one)} {Class(two)}");
        string Id(SourceStructure.Element e) => Encoding.Latin1.GetString(((PdfString)e.Kids[0].Element!.Dict.Get("ID")!).Bytes);
        string Header(SourceStructure.Element e) => Encoding.Latin1.GetString(((PdfString)((PdfArray)((PdfDict)r.Resolve(e.Kids[1].Element!.Dict.Get("A"))!).Get("Headers")!).Items[0]).Bytes);
        Equal("ids are one element's, and what names them follows", "id1 id1 id1-2 id1-2", $"{Id(one)} {Header(one)} {Id(two)} {Header(two)}");
    }

    private static void Hostile()
    {
        byte[] Tree(string root, params string[] more) => Build([
            "<< /Type /Catalog /Pages 2 0 R /StructTreeRoot 5 0 R >>", "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 300 300] /Contents 4 0 R /StructParents 0 >>", Stream("", "/P << /MCID 0 >> BDC EMC"), root, .. more]);
        string Kept(byte[] pdf) => PdfReader.Open(PdfDocument.Open(pdf).ToArray()).Structure is { } s ? Count(s.Tops).ToString() : "none";
        // Broken files are refused as any other, or saved.
        var random = new Random(7);
        foreach (byte[] sound in (byte[][])[Other(), Report()])
            for (int i = 0; i < 300; i++)
            {
                byte[] broken = [.. sound];
                for (int n = random.Next(1, 6); n > 0; n--) broken[random.Next(broken.Length)] = (byte)"0123456789 /<>[]RKPS"[random.Next(20)];
                foreach (Action act in (Action[])[() => PdfDocument.Open(broken).ToArray(), () => PdfDocument.Merge([broken, sound]).ToArray(), () => PdfRedactor.Redact(broken, p => p.Text("secret").Text("4500"))])
                    try { act(); }
                    catch (Exception e) when (e is InvalidDataException or NotSupportedException or PdfPasswordException || e is InvalidOperationException && (e.Message.StartsWith("The redaction could not", StringComparison.Ordinal) || e.Message.Contains("at least one page"))) { }
            }

        static int Count(IEnumerable<SourceStructure.Element> list) => list.Sum(e => 1 + Count(e.Kids.Where(k => k.Element is not null).Select(k => k.Element!)));

        Equal("an element inside itself is read once", "2", Kept(Tree("<< /Type /StructTreeRoot /K 6 0 R >>", "<< /S /Sect /K [7 0 R 6 0 R] >>", "<< /S /P /Pg 3 0 R /K [0 6 0 R 7 0 R] >>")));
        Equal("a mark no page has room for is left out", "1", Kept(Tree("<< /Type /StructTreeRoot /K [6 0 R 7 0 R] >>", "<< /S /P /Pg 3 0 R /K 2000000000 >>", "<< /S /P /Pg 3 0 R /K 0 >>")));
        Equal("a tree of nothing is none", "none", Kept(Tree("<< /Type /StructTreeRoot /K [6 0 R 99 0 R null (x)] >>", "<< /S /P /Pg 99 0 R /K 0 >>")));
        Equal("a root that is no dictionary is none", "none", Kept(Tree("[1 2]")));
        Equal("an object no page lists is not dragged in", "1", Kept(Tree("<< /Type /StructTreeRoot /K 6 0 R >>", "<< /S /P /Pg 3 0 R /K [0 << /Type /OBJR /Obj 7 0 R >>] >>", "<< /Type /Annot /Contents (gone) >>")));
        // A list of elements that each hold the list again: read at every naming, it was five million elements.
        Equal("a list that its own elements name is read once, and the element left with nothing goes", "1", Kept(Tree("<< /Type /StructTreeRoot /K 6 0 R >>", "[ << /S /Div /Pg 3 0 R /K 6 0 R >> << /S /P /Pg 3 0 R /K [0 6 0 R] >> ]")));
        // Marks said to be inside forms, each form with room for 200 000: every one took a place in the new parent tree.
        string inForms = string.Concat(Enumerable.Range(0, 2000).Select(i => $"<< /Type /MCR /Stm {8 + i % 40} 0 R /MCID 199999 >> "));
        long before = GC.GetAllocatedBytesForCurrentThread();
        Equal("marks in forms are counted with those of pages", "1", Kept(Tree("<< /Type /StructTreeRoot /K 6 0 R >>",
            [$"<< /S /P /Pg 3 0 R /K [0 {inForms} << /Type /MCR /Stm 99 0 R /MCID 5 >>] >>", "null", .. Enumerable.Repeat(Stream("/Type /XObject /Subtype /Form /BBox [0 0 1 1]", ""), 40)])));
        Check("and take no memory without end", GC.GetAllocatedBytesForCurrentThread() - before < 1_500_000_000, $"{(GC.GetAllocatedBytesForCurrentThread() - before) >> 20} MB");
        string deep = string.Concat(Enumerable.Range(6, 3000).Select(i => $"<< /S /Div /Pg 3 0 R /K [0 {i + 1} 0 R] >>|"));
        Equal("a tree deeper than any is cut", "257", Kept(Tree("<< /Type /StructTreeRoot /K 6 0 R >>", [.. deep.Split('|', StringSplitOptions.RemoveEmptyEntries), "null"])));
    }

    private static void Untagged()
    {
        byte[] pdf = PdfDocument.Open(TestData.Pdf("arkki-2pages")).ToArray();
        Equal("a file without tags gets none", "none", MarkInfo(pdf));
        foreach (string name in (string[])["libreoffice"])
        {
            byte[] kept = PdfDocument.Open(TestData.Pdf(name)).ToArray();
            SourceStructure before = PdfReader.Open(TestData.Pdf(name)).Structure!, after = PdfReader.Open(kept).Structure!;
            Equal($"the tags of {name} are the same after", Outline(before.Tops), Outline(after.Tops));
            External.QpdfClean($"the tags of {name}", kept);
        }

        static string Outline(IEnumerable<SourceStructure.Element> list) =>
            string.Join(" ", list.Select(e => $"{e.Type}[{string.Join(",", e.Kids.Where(k => k.Element is null).Select(k => $"{k.Page}:{k.Mark}"))}]({Outline(e.Kids.Where(k => k.Element is not null).Select(k => k.Element!))})"));
    }
}
