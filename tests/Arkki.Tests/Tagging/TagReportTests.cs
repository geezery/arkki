using Arkki.Pdf;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;
using static Arkki.Tests.HandMadePdf;

namespace Arkki.Tests;

/// <summary>The tags of a file, checked: what the report finds in files made wrong by hand, and that it finds nothing in files that are right.</summary>
internal static class TagReportTests
{
    public static void Run()
    {
        Sound();
        Document();
        Content();
        Links();
        Elements();
        Tables();
        Lists();
        Annotations();
        Forms();
        Many();
        Hostile();
        AfterChanges();
    }

    private const string Good = "/MarkInfo << /Marked true >> /Lang (en) /ViewerPreferences << /DisplayDocTitle true >>";
    private const string OneP = "/P << /MCID 0 >> BDC BT /F1 12 Tf 20 250 Td (Hello) Tj ET EMC";
    private const string Root = "<< /Type /StructTreeRoot /K [6 0 R] /ParentTree << /Nums [0 [6 0 R]] >> >>";
    private const string P = "<< /Type /StructElem /S /P /P 5 0 R /Pg 3 0 R /K 0 >>";

    /// <summary>A tagged file of one page: the catalog, the pages, the page, its content, the root of the tags, and the objects from 6 on.</summary>
    private static byte[] File(string content, string root, string[] objects, string catalog = Good, string page = "/StructParents 0", string resources = "") => Build(
    [
        $"<< /Type /Catalog /Pages 2 0 R /StructTreeRoot 5 0 R {catalog} >>", Pages(3),
        $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 300 300] /Contents 4 0 R /Resources << /Font << /F1 << /Type /Font /Subtype /Type1 /BaseFont /Helvetica >> >> {resources} >> {page} >>",
        Stream("", content), root, .. objects,
    ]);

    /// <summary>Everything found but the missing title, which every file made here lacks.</summary>
    private static string Found(byte[] pdf) => string.Join("; ", PdfReader.Open(pdf).GetTagReport().Issues.Where(i => i.Kind != PdfTagIssueKind.NoTitle));

    private static void Sound()
    {
        Equal("tag report: a file that is right", "", Found(File(OneP, Root, [P])));

        // What Arkki writes as PDF/UA-1, which veraPDF passes in CI, has nothing to find.
        var doc = new PdfDocument { PdfUA1 = true, Language = "en", Info = { Title = "Report", CreationDate = TestData.Date } };
        var body = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
        var table = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Pt(80), HAlign.Right)]).SetHeader(body with { Bold = true }, "Item", "Amount");
        table.AddRow(body, "Machining", "258,00");
        new FlowDocument
        {
            Content = new Column(
                new TextBlock("Report", body with { Size = 18 }) { HeadingLevel = 1 },
                new TextBlock("Words of the report.", body),
                new ListBlock(body, ListMarker.Number).Add("One").Add("Two"),
                table,
                new TextBlock([new TextSpan("See ", body), new TextSpan("the site", body) { Link = new Uri("https://example.com/"), LinkDescription = "The site of the example" }])),
        }.RenderTo(doc);
        PdfTagReport own = PdfReader.Open(doc.ToArray()).GetTagReport();
        Check("tag report: Arkki's own PDF/UA-1 is clean", own.IsClean && own.IsTagged && own.IsComplete, string.Join("; ", own.Issues));
        Equal("tag report: the claim of the metadata", 1, own.PdfUAPart);

        foreach (string file in Directory.GetFiles(Path.Combine(TestData.Root, "docs", "showcase"), "*.pdf").Order(StringComparer.Ordinal))
        {
            if (Path.GetFileName(file).Contains("encrypted")) continue;
            PdfTagReport report = PdfReader.Open(System.IO.File.ReadAllBytes(file)).GetTagReport();
            if (report.PdfUAPart == 1) Check($"tag report: {Path.GetFileName(file)} of the showcase is clean", report.IsClean, string.Join("; ", report.Issues));
        }

        var plain = new PdfDocument();
        plain.AddPage(100, 100).Canvas.FillRect(0, 0, 10, 10);
        PdfTagReport none = PdfReader.Open(plain.ToArray()).GetTagReport();
        Check("tag report: a file without tags says only that", !none.IsTagged && !none.IsClean && none.IsComplete && none.PdfUAPart is null && none.Issues.Count == 1 && none.Issues[0].Kind == PdfTagIssueKind.NotTagged);
        Equal("tag report: no tags, in words", "the file has no tags", none.Issues[0].ToString());
        Check("tag report: a tree that holds nothing is no tags", !PdfReader.Open(File("BT (x) Tj ET", "<< /Type /StructTreeRoot /K [] >>", [])).GetTagReport().IsTagged);
    }

    private static void Document()
    {
        Equal("tag report: what a document must say", "the file does not say that it is tagged; the title is not shown in the window; the language is not said, at P",
            Found(File(OneP, Root, [P], catalog: "")));
        Equal("tag report: a file that doubts its own tags", "the file says that its tags may be wrong",
            Found(File(OneP, Root, [P], catalog: "/MarkInfo << /Marked true /Suspects true >> /Lang (en) /ViewerPreferences << /DisplayDocTitle true >>")));
        Equal("tag report: a language that is none", "the language is not said: the document's language is 'English, mostly', which is not a language tag such as en or fi-FI; the language is not said, at P",
            Found(File(OneP, Root, [P], catalog: Good.Replace("(en)", "(English, mostly)"))));
        Equal("tag report: an element may say the language", "",
            Found(File(OneP, Root, ["<< /Type /StructElem /S /P /P 5 0 R /Pg 3 0 R /K 0 /Lang (fi-FI) >>"], catalog: Good.Replace("/Lang (en)", ""))));
        Equal("tag report: so may one above it", "",
            Found(File(OneP, Root, ["<< /Type /StructElem /S /Document /P 5 0 R /Lang (fi) /K 7 0 R >>", "<< /Type /StructElem /S /P /P 6 0 R /Pg 3 0 R /K 0 >>"],
                catalog: Good.Replace("/Lang (en)", "")).Replace("[0 [6 0 R]]"u8, "[0 [7 0 R]]"u8)));

        // The title and the claim of PDF/UA come from the metadata too.
        const string xmp = "<x:xmpmeta xmlns:x='adobe:ns:meta/'><rdf:RDF xmlns:rdf='http://www.w3.org/1999/02/22-rdf-syntax-ns#'><rdf:Description rdf:about='' xmlns:dc='http://purl.org/dc/elements/1.1/' "
            + "xmlns:pdfuaid='http://www.aiim.org/pdfua/ns/id/'><dc:title><rdf:Alt><rdf:li xml:lang='x-default'>A title</rdf:li></rdf:Alt></dc:title><pdfuaid:part>1</pdfuaid:part></rdf:Description></rdf:RDF></x:xmpmeta>";
        PdfTagReport withTitle = PdfReader.Open(File(OneP, Root, [P, Stream("/Type /Metadata /Subtype /XML", xmp)], catalog: Good + " /Metadata 7 0 R")).GetTagReport();
        Check("tag report: a title in the metadata is a title", withTitle.IsClean && withTitle.PdfUAPart == 1, string.Join("; ", withTitle.Issues));
        PdfTagReport asAttribute = PdfReader.Open(File(OneP, Root, [P, Stream("/Type /Metadata /Subtype /XML", xmp.Replace("<pdfuaid:part>1</pdfuaid:part>", "").Replace("rdf:about=''", "rdf:about='' pdfuaid:part='2'"))],
            catalog: Good + " /Metadata 7 0 R")).GetTagReport();
        Equal("tag report: the claim written as an attribute", 2, asAttribute.PdfUAPart);
        PdfTagReport broken = PdfReader.Open(File(OneP, Root, [P, Stream("/Type /Metadata /Subtype /XML", "<x:xmpmeta")], catalog: Good + " /Metadata 7 0 R")).GetTagReport();
        Check("tag report: metadata that cannot be read says nothing", broken.PdfUAPart is null && broken.Issues.Single().Kind == PdfTagIssueKind.NoTitle);
        Equal("tag report: no title, in words", "the document has no title", broken.Issues[0].ToString());
    }

    private static void Content()
    {
        Equal("tag report: what is neither tagged nor decoration", "page index 0: content that is neither tagged nor decoration (4): 1 of text, 2 of pictures, 1 of shapes",
            Found(File(OneP + " BT /F1 12 Tf 20 200 Td (Loose) Tj ET 0 0 10 10 re f BI /W 1 /H 1 /BPC 8 /CS /G ID x EI /Sh0 sh /Artifact BMC 0 0 5 5 re f EMC", Root, [P])));
        Equal("tag report: decoration, clipping and moving on are no content", "",
            Found(File(OneP + " /Artifact << /Type /Pagination >> BDC BT (Page 1) Tj ET EMC 0 0 10 10 re W n BT [-250] TJ () Tj ET /Span << /Lang (fi) >> BDC EMC", Root, [P])));
        Equal("tag report: words inside a sequence without a number are not tagged", "page index 0: content that is neither tagged nor decoration: 1 of text",
            Found(File(OneP + " /Span << /ActualText (x) >> BDC BT (y) Tj ET EMC", Root, [P])));
        Equal("tag report: decoration inside a tag, and a tag inside decoration", "page index 0: decoration and tagged content inside one another (2)",
            Found(File("/P << /MCID 0 >> BDC BT (Hello) Tj ET /Artifact BMC 0 0 5 5 re f EMC EMC /Artifact BMC /P << /MCID 1 >> BDC BT (x) Tj ET EMC EMC",
                "<< /Type /StructTreeRoot /K [6 0 R] /ParentTree << /Nums [0 [6 0 R 6 0 R]] >> >>", ["<< /Type /StructElem /S /P /P 5 0 R /Pg 3 0 R /K [0 1] >>"])));
        Equal("tag report: marked content that no element holds", "page index 0: marked content that no element holds",
            Found(File(OneP + " /P << /MCID 4 >> BDC BT (Lost) Tj ET EMC", Root, [P])));
        Equal("tag report: an element whose content is not on the page", "page index 0: an element holds content the page does not have, at P: marked content 7; page index 0: the parent tree does not lead back to the element",
            Found(File(OneP, Root, ["<< /Type /StructElem /S /P /P 5 0 R /Pg 3 0 R /K [0 7] >>"])));
        Equal("tag report: a parent tree that names another element", "page index 0: the parent tree does not lead back to the element",
            Found(File(OneP, Root.Replace("[0 [6 0 R]]", "[0 [5 0 R]]"), [P])));
        Equal("tag report: a page without its list in the parent tree", "page index 0: the parent tree does not lead back to the element: the page has no list in the parent tree",
            Found(File(OneP, Root, [P], page: "")));
        Equal("tag report: no parent tree at all", "the parent tree does not lead back to the element: the file has no parent tree, or one that cannot be read",
            Found(File(OneP, "<< /Type /StructTreeRoot /K [6 0 R] >>", [P])));
        Equal("tag report: properties by name", "", Found(File(OneP.Replace("<< /MCID 0 >>", "/M0"), Root, [P], resources: "/Properties << /M0 << /MCID 0 >> >>")));

        // Content that cannot be decoded: the report says so, and does not call what it could not see missing.
        byte[] undecoded = File(OneP, Root, [P]).Replace("<<  /Length"u8, "<< /Filter /JBIG2Decode /Length"u8);
        PdfTagReport report = PdfReader.Open(undecoded).GetTagReport();
        Check("tag report: content that cannot be read", !report.IsComplete && !report.IsClean && report.Issues.Count(i => i.Kind == PdfTagIssueKind.ContentNotRead && i.PageIndex == 0) == 1
            && report.Issues.All(i => i.Kind != PdfTagIssueKind.ElementWithoutContent), string.Join("; ", report.Issues));
    }

    private static byte[] Replace(this byte[] file, ReadOnlySpan<byte> from, ReadOnlySpan<byte> to)
    {
        int at = file.AsSpan().IndexOf(from);
        if (at < 0) throw new InvalidOperationException("The file made by hand does not have what the test changes.");
        // The same length keeps the cross-reference table right; a different one makes the reader find the objects itself.
        return [.. file.AsSpan(0, at), .. to, .. file.AsSpan(at + from.Length)];
    }

    private static void Links()
    {
        const string content = "/Link << /MCID 0 >> BDC BT /F1 12 Tf 20 250 Td (The site) Tj ET EMC";
        const string root = "<< /Type /StructTreeRoot /K [6 0 R] /ParentTree << /Nums [0 [6 0 R] 1 6 0 R] >> >>";
        const string link = "<< /Type /StructElem /S /Link /P 5 0 R /Pg 3 0 R /K [0 << /Type /OBJR /Obj 7 0 R >>] >>";
        const string annot = "<< /Type /Annot /Subtype /Link /Rect [20 245 80 262] /StructParent 1 /Contents (The site of the example) /A << /S /URI /URI (https://example.com/) >> >>";
        const string page = "/StructParents 0 /Annots [7 0 R] /Tabs /S";
        Equal("tag report: a link that is right", "", Found(File(content, root, [link, annot], page: page)));
        Equal("tag report: a link that nothing describes", "page index 0: an annotation without a description, at Link: a link",
            Found(File(content, root, [link, annot.Replace("/Contents (The site of the example)", "")], page: page)));
        Equal("tag report: a page whose tab order is its own", "page index 0: the tab order does not follow the tags",
            Found(File(content, root, [link, annot], page: "/StructParents 0 /Annots [7 0 R]")));
        Equal("tag report: a link that no element holds", "page index 0: an annotation that no element holds: 1 Link",
            Found(File(content, root, [link.Replace("<< /Type /OBJR /Obj 7 0 R >>", ""), annot], page: page)));
        Equal("tag report: a link in a paragraph", "page index 0: an annotation in an element of the wrong kind, at P: a link in P, not in Link",
            Found(File(content.Replace("/Link", "/P"), root, [link.Replace("/S /Link", "/S /P"), annot], page: page)));
        Equal("tag report: a link whose way back leads elsewhere", "page index 0: the parent tree does not lead back to the element: annotations",
            Found(File(content, root.Replace("1 6 0 R", "1 5 0 R"), [link, annot], page: page)));
        Equal("tag report: annotations that are not shown are not asked for", "",
            Found(File(OneP, Root, [P, "<< /Type /Annot /Subtype /Popup /Rect [0 0 10 10] >>", "<< /Type /Annot /Subtype /Text /Rect [0 0 10 10] /F 2 >>", "<< /Type /Annot /Subtype /Widget /FT /Sig /Rect [0 0 0 0] >>",
                "<< /Type /Annot /Subtype /PrinterMark /Rect [0 0 10 10] >>"], page: "/StructParents 0 /Annots [7 0 R 8 0 R 9 0 R 10 0 R]")));
    }

    private static string Tree(string kids, params string[] elements) =>
        Found(File(OneP, $"<< /Type /StructTreeRoot /K {kids} /ParentTree << /Nums [0 [{6 + elements.Length - 1} 0 R]] >> /RoleMap << /Para /P /Loop1 /Loop2 /Loop2 /Loop1 >> /ClassMap << /Head << /O /Table /Scope /Row >> >> >>", elements));

    private static string E(string type, string holds, string more = "") => $"<< /Type /StructElem /S /{type} /P 5 0 R /Pg 3 0 R /K {holds} {more} >>";

    private static void Elements()
    {
        Equal("tag report: a picture without words", "page index 0: no words in place of a picture or a formula, at Figure", Tree("[6 0 R]", E("Figure", "0")));
        Equal("tag report: a picture with words", "", Tree("[6 0 R]", E("Figure", "0", "/Alt (A chart)")));
        Equal("tag report: a picture whose text is given", "", Tree("[6 0 R]", E("Figure", "0", "/ActualText (Arkki)")));
        Equal("tag report: an empty description is none", "page index 0: no words in place of a picture or a formula, at Formula", Tree("[6 0 R]", E("Formula", "0", "/Alt ( )")));

        Equal("tag report: headings in order", "", Tree("[6 0 R 7 0 R 8 0 R 9 0 R 10 0 R]", E("H1", "[]"), E("H2", "[]"), E("H3", "[]"), E("H2", "[]"), E("P", "0")));
        Equal("tag report: a heading level skipped", "a heading level is skipped, at H3: level 3 after level 1", Tree("[6 0 R 7 0 R 8 0 R]", E("H1", "[]"), E("H3", "[]"), E("P", "0")));
        Equal("tag report: a first heading that is not the first level", "page index 0: a heading level is skipped, at H2: the first heading is of level 2", Tree("[6 0 R]", E("H2", "0")));

        Equal("tag report: a tag the role map explains", "", Tree("[6 0 R]", E("Para", "0")));
        Equal("tag report: tags nobody explains", "a tag that is not standard and not explained (2): Fancy; a tag that is not standard and not explained: Loop1",
            Tree("[6 0 R]", E("Fancy", "[7 0 R 8 0 R]"), E("Fancy", "[]"), E("Loop1", "0")));
        Equal("tag report: the way to an element counts those of its kind", "page index 0: no words in place of a picture or a formula, at Document > Sect[2] > Figure",
            Tree("[6 0 R]", E("Document", "[7 0 R 8 0 R]"), E("Sect", "[]"), E("Sect", "[9 0 R]"), E("Figure", "0")));
    }

    private static void Tables()
    {
        const string scope = "/A << /O /Table /Scope /Column >>";
        Equal("tag report: a table that is right", "",
            Tree("[6 0 R]", E("Table", "[7 0 R 8 0 R 10 0 R]"), E("Caption", "[]"), E("THead", "[9 0 R]"), E("TR", "[12 0 R]"), E("TBody", "[11 0 R]"), E("TR", "[13 0 R]"), E("TH", "[]", scope), E("TD", "0")));
        Equal("tag report: a cell straight in a table, and a paragraph in a row",
            "a part of a table is in the wrong place, at Table > TD: TD inside Table; a part of a table is in the wrong place, at Table > TR > P: P straight inside TR",
            Tree("[6 0 R]", E("Table", "[7 0 R 8 0 R]"), E("TD", "[]"), E("TR", "[9 0 R 10 0 R]"), E("P", "[]"), E("TD", "0")));
        Equal("tag report: a row with no table", "page index 0: a part of a table is in the wrong place, at TR: TR at the top of the tree", Tree("[6 0 R]", E("TR", "[7 0 R]"), E("TD", "0")));
        Equal("tag report: a header that does not say what it heads", "a header cell does not say what it heads, at Table > TR > TH",
            Tree("[6 0 R]", E("Table", "[7 0 R]"), E("TR", "[8 0 R 9 0 R]"), E("TH", "[]"), E("TD", "0")));
        Equal("tag report: a table whose cells name their headers needs no scope", "",
            Tree("[6 0 R]", E("Table", "[7 0 R]"), E("TR", "[8 0 R 9 0 R]"), E("TH", "[]", "/ID (h1)"), E("TD", "0", "/A [<< /O /Table /Headers [(h1)] >> 0]")));
        Equal("tag report: a scope from a class", "", Tree("[6 0 R]", E("Table", "[7 0 R]"), E("TR", "[8 0 R 9 0 R]"), E("TH", "[]", "/C /Head"), E("TD", "0")));
        Equal("tag report: a table inside a cell is judged by itself", "page index 0: a header cell does not say what it heads, at Table > TR > TD > Table > TR > TH",
            Tree("[6 0 R]", E("Table", "[7 0 R]"), E("TR", "[8 0 R]"), E("TD", "[9 0 R]", "/A << /O /Table /Headers [(x)] >>"), E("Table", "[10 0 R]"), E("TR", "[11 0 R]"), E("TH", "0")));
    }

    private static void Lists()
    {
        Equal("tag report: a list that is right", "", Tree("[6 0 R]", E("L", "[7 0 R 9 0 R]"), E("LI", "[8 0 R 10 0 R]"), E("Lbl", "[]"), E("L", "[]"), E("LBody", "0")));
        Equal("tag report: a paragraph straight in a list, and an item with no list",
            "a part of a list is in the wrong place, at L > P: P straight inside L; page index 0: a part of a list is in the wrong place, at LI: LI at the top of the tree",
            Tree("[6 0 R 8 0 R]", E("L", "[7 0 R]"), E("P", "[]"), E("LI", "[9 0 R]"), E("LBody", "0")));
        Equal("tag report: words straight in an item", "page index 0: a part of a list is in the wrong place, at L > LI > P: P straight inside LI", Tree("[6 0 R]", E("L", "[7 0 R]"), E("LI", "[8 0 R]"), E("P", "0")));
    }

    private static void Annotations()
    {
        const string root = "<< /Type /StructTreeRoot /K [6 0 R 7 0 R] /ParentTree << /Nums [0 [6 0 R] 1 7 0 R] >> >>";
        const string form = "<< /Type /StructElem /S /Form /P 5 0 R /Pg 3 0 R /K << /Type /OBJR /Obj 8 0 R >> >>";
        const string field = "<< /Type /Annot /Subtype /Widget /FT /Tx /T (name) /TU (Your name) /Rect [20 200 120 220] /StructParent 1 >>";
        const string page = "/StructParents 0 /Annots [8 0 R] /Tabs /S";
        Equal("tag report: a field that is right", "", Found(File(OneP, root, [P, form, field], page: page)));
        Equal("tag report: a field with no name to say", "page index 0: an annotation without a description, at Form: the form field 'person.name' has no name to say",
            Found(File(OneP, root, [P, form, field.Replace("/TU (Your name)", "/Parent 9 0 R"), "<< /T (person) /Kids [8 0 R] >>"], page: page)));
        Equal("tag report: a field named by the field above it", "",
            Found(File(OneP, root, [P, form, field.Replace("/TU (Your name)", "/Parent 9 0 R"), "<< /T (person) /TU (The person) /Kids [8 0 R] >>"], page: page)));
        Equal("tag report: a note is described by its element too", "",
            Found(File(OneP, root, [P, form.Replace("/S /Form", "/S /Annot /Alt (A note on the margin)"), "<< /Type /Annot /Subtype /Text /Rect [20 200 40 220] /StructParent 1 >>"], page: page)));
        Equal("tag report: a note that nothing describes, in a paragraph",
            "page index 0: an annotation in an element of the wrong kind, at P[2]: an annotation (Text) in P, not in Annot; page index 0: an annotation without a description, at P[2]: an annotation (Text)",
            Found(File(OneP, root, [P, form.Replace("/S /Form", "/S /P"), "<< /Type /Annot /Subtype /Text /Rect [20 200 40 220] /StructParent 1 >>"], page: page)));
    }

    /// <summary>Content that reaches the page through a form, with marks of its own, and pictures that elements hold whole.</summary>
    private static void Forms()
    {
        const string root = "<< /Type /StructTreeRoot /K [6 0 R 7 0 R] /ParentTree << /Nums [0 [6 0 R] 1 [7 0 R]] >> >>";
        const string inForm = "<< /Type /StructElem /S /P /P 5 0 R /Pg 3 0 R /K << /Type /MCR /Stm 8 0 R /MCID 0 >> >>";
        string form = Stream("/Type /XObject /Subtype /Form /BBox [0 0 100 100] /StructParents 1", "/P << /MCID 0 >> BDC BT (In a form) Tj ET EMC");
        Equal("tag report: the marks of a form", "", Found(File(OneP + " /Fm0 Do", root, [P, inForm, form], resources: "/XObject << /Fm0 8 0 R >>")));
        Equal("tag report: an element whose content is not in its form", "page index 0: marked content that no element holds; page index 0: an element holds content the page does not have, at P[2]: marked content 3",
            Found(File(OneP + " /Fm0 Do", root, [P, inForm.Replace("/MCID 0", "/MCID 3"), form], resources: "/XObject << /Fm0 8 0 R >>")));
        Equal("tag report: a form outside the parent tree tags nothing", "page index 0: content that is neither tagged nor decoration: 1 of text",
            Found(File(OneP + " /Fm0 Do", Root, [P, "<< >>", form.Replace("/StructParents 1", "")], resources: "/XObject << /Fm0 8 0 R >>")));
        Equal("tag report: a form painted inside a tag belongs to the tag", "",
            Found(File(OneP.Replace("ET EMC", "ET /Fm0 Do EMC"), Root, [P, "<< >>", form.Replace("/StructParents 1", "")], resources: "/XObject << /Fm0 8 0 R >>")));
        string image = Stream("/Type /XObject /Subtype /Image /Width 1 /Height 1 /ColorSpace /DeviceGray /BitsPerComponent 8", "x");
        Equal("tag report: a picture painted with no tag", "page index 0: content that is neither tagged nor decoration: 1 of pictures",
            Found(File(OneP + " /Im0 Do", Root, [P, "<< >>", image], resources: "/XObject << /Im0 8 0 R >>")));
        Equal("tag report: a picture that an element holds whole", "",
            Found(File(OneP + " /Im0 Do", "<< /Type /StructTreeRoot /K [6 0 R 7 0 R] /ParentTree << /Nums [0 [6 0 R]] >> >>",
                [P, "<< /Type /StructElem /S /Figure /Alt (A dot) /P 5 0 R /Pg 3 0 R /K << /Type /OBJR /Obj 8 0 R >> >>", image], resources: "/XObject << /Im0 8 0 R >>")));
    }

    private static void Many()
    {
        // A fault a file has five hundred times is listed two hundred times, and the rest are counted.
        string[] figures = [.. Enumerable.Range(0, 500).Select(_ => E("Figure", "[]")), P];
        byte[] pdf = File(OneP, $"<< /Type /StructTreeRoot /K [{string.Join(" ", Enumerable.Range(6, 501).Select(n => $"{n} 0 R"))}] /ParentTree << /Nums [0 [506 0 R]] >> >>", figures);
        PdfTagReport report = PdfReader.Open(pdf).GetTagReport();
        List<PdfTagIssue> found = [.. report.Issues.Where(i => i.Kind == PdfTagIssueKind.FigureWithoutDescription)];
        Check("tag report: many of a kind are counted after two hundred", found.Count == 201 && found.Take(200).All(i => i.Count == 1 && i.Element is not null) && found[200].Count == 300 && found[200].Element is null,
            $"{found.Count} {found[^1]}");
        Equal("tag report: the way to one of many", "Figure[200]", found[199].Element);
        Equal("tag report: the rest, in words", "no words in place of a picture or a formula (300): more of the same, not listed one by one", found[200].ToString());
    }

    private static void Hostile()
    {
        // Elements that hold one another, a form that paints itself and sequences that never end: the report ends all the same.
        string loop = Found(File(OneP + " /Fm0 Do " + string.Concat(Enumerable.Repeat("/Span BMC ", 2000)) + "BT (x) Tj ET",
            "<< /Type /StructTreeRoot /K [6 0 R] /ParentTree << /Nums [0 [6 0 R]] >> >>",
            ["<< /Type /StructElem /S /P /P 5 0 R /Pg 3 0 R /K [0 7 0 R] >>", "<< /Type /StructElem /S /Span /P 6 0 R /K [6 0 R 7 0 R] >>", Stream("/Type /XObject /Subtype /Form /BBox [0 0 1 1] /Resources << /XObject << /Fm0 8 0 R >> >>", "/Fm0 Do BT (y) Tj ET")],
            resources: "/XObject << /Fm0 8 0 R >>"));
        Equal("tag report: a file that turns on itself", "page index 0: content that is neither tagged nor decoration (2): 2 of text", loop);
        byte[] deep = File(OneP, "<< /Type /StructTreeRoot /K [6 0 R] /ParentTree << /Nums [0 [6 0 R]] >> >>",
            [.. Enumerable.Range(6, 600).Select(n => $"<< /Type /StructElem /S /Div /K {n + 1} 0 R >>"), "<< /Type /StructElem /S /P /Pg 3 0 R /K 0 >>"]);
        Check("tag report: a tree deeper than any is read as far as trees go", PdfReader.Open(deep).GetTagReport() is { } report && report.Issues.Count < 10);

        // A file with a little of everything, damaged at random: the report ends with findings or with one of the reader's exceptions.
        byte[] rich = File("/P << /MCID 0 >> BDC BT /F1 12 Tf 20 250 Td (Hello) Tj ET EMC /Link << /MCID 1 >> BDC BT (The site) Tj ET EMC /Fm0 Do /Artifact BMC 0 0 5 5 re f EMC BT (Loose) Tj ET",
            "<< /Type /StructTreeRoot /K [6 0 R] /ParentTree << /Nums [0 [7 0 R 8 0 R] 1 8 0 R 2 [9 0 R]] >> /RoleMap << /Para /P >> /ClassMap << /Head << /O /Table /Scope /Row >> >> >>",
            [
                "<< /Type /StructElem /S /Document /P 5 0 R /K [7 0 R 8 0 R 9 0 R 10 0 R 14 0 R] >>",
                "<< /Type /StructElem /S /H1 /P 6 0 R /Pg 3 0 R /K 0 >>",
                "<< /Type /StructElem /S /Link /P 6 0 R /Pg 3 0 R /K [1 << /Type /OBJR /Obj 16 0 R >>] >>",
                "<< /Type /StructElem /S /Para /P 6 0 R /Pg 3 0 R /K << /Type /MCR /Stm 17 0 R /MCID 0 >> >>",
                "<< /Type /StructElem /S /Table /P 6 0 R /K [11 0 R] >>", "<< /Type /StructElem /S /TR /P 10 0 R /K [12 0 R 13 0 R] >>",
                "<< /Type /StructElem /S /TH /P 11 0 R /C /Head /K [] >>", "<< /Type /StructElem /S /TD /P 11 0 R /A << /O /Table /Headers [(h)] >> /K [] >>",
                "<< /Type /StructElem /S /L /P 6 0 R /K [15 0 R] >>", "<< /Type /StructElem /S /LI /P 14 0 R /K [] >>",
                "<< /Type /Annot /Subtype /Link /Rect [20 245 80 262] /StructParent 1 /Contents (The site) /A << /S /URI /URI (https://example.com/) >> >>",
                Stream("/Type /XObject /Subtype /Form /BBox [0 0 100 100] /StructParents 2", "/P << /MCID 0 >> BDC BT (In a form) Tj ET EMC"),
            ], page: "/StructParents 0 /Annots [16 0 R] /Tabs /S", resources: "/XObject << /Fm0 17 0 R >>");
        Equal("tag report: a file with a little of everything", "page index 0: content that is neither tagged nor decoration: 1 of text", Found(rich));
        FuzzTests.RunOn("tag report", [rich], data => PdfReader.Open(data).GetTagReport());
    }

    /// <summary>What Arkki does to tagged files leaves tags that lead where they say: the report has nothing to say of their structure.</summary>
    private static void AfterChanges()
    {
        static byte[] Report()
        {
            var doc = new PdfDocument { PdfUA1 = true, Language = "en", Info = { Title = "Report", CreationDate = TestData.Date } };
            PdfFont font = doc.AddFont(TestData.Regular);
            PdfCanvas a = doc.AddPage(300, 300).Canvas;
            a.Text(font, 14, 20, 30, "Report", PdfTag.H1);
            a.Text(font, 10, 20, 60, "Account FI21 1234", PdfTag.P);
            PdfCanvas b = doc.AddPage(300, 300).Canvas;
            b.Tag(PdfTag.Figure, "A chart of the salary 4500", () => b.FillRect(20, 20, 50, 50));
            b.Text(font, 10, 20, 100, "The end", PdfTag.P);
            return doc.ToArray();
        }

        static string Structure(byte[] pdf) => string.Join("; ", PdfReader.Open(pdf).GetTagReport().Issues.Where(i => i.Kind is not (PdfTagIssueKind.NoTitle or PdfTagIssueKind.TitleNotShown)));

        byte[] report = Report();
        Equal("tag report: opened and saved", "", Structure(PdfDocument.Open(report).ToArray()));
        Equal("tag report: one page taken out", "", Structure(PdfDocument.ExtractPages(report, [1]).ToArray()));
        Equal("tag report: two files merged", "", Structure(PdfDocument.Merge([report, report]).ToArray()));

        PdfDocument stamped = PdfDocument.Open(report);
        stamped.Pages[0].Canvas.Text(stamped.AddFont(TestData.Regular), 8, 20, 280, "COPY");
        Equal("tag report: a stamp is decoration", "", Structure(stamped.ToArray()));

        PdfRedactionResult redacted = PdfRedactor.Redact(report, p => p.Text("FI21 1234"));
        Equal("tag report: a redacted file", "", Structure(redacted.Pdf));

        var plain = new PdfDocument { Info = { CreationDate = TestData.Date } };
        plain.AddPage(300, 300).Canvas.Text(plain.AddFont(TestData.Regular), 10, 20, 30, "No tags here");
        Equal("tag report: merged with a file without tags", "the file says that its tags may be wrong; page index 2: content that is neither tagged nor decoration: 1 of text",
            Structure(PdfDocument.Merge([report, plain.ToArray()]).ToArray()));
    }
}
