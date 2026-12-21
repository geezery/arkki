using Arkki.Pdf;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Template themes ("@name" colours and sizes) and parts shared between templates.</summary>
internal static class TemplatePartTests
{
    public static void Run()
    {
        ThemeFontsAndData();
        Themes();
        Parts();
        Mistakes();
    }

    private static TemplateResources Resources(PdfDocument doc) =>
        new TemplateResources().AddFont("sans", new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)));

    private static void ThemeFontsAndData()
    {
        var doc = new PdfDocument();
        var sans = new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold));
        var serif = new FontFamily(doc.AddFont(TestData.Bold), doc.AddFont(TestData.Bold));
        TemplateResources Resources(TemplateTheme theme) => new TemplateResources { Theme = theme }.AddFont("sans", sans).AddFont("serif", serif);
        string json = """
            { "version": 1, "theme": { "fonts": { "heading": "sans" } },
              "styles": { "h": { "font": "@heading", "size": 12 } },
              "content": { "type": "column", "children": [ { "type": "text", "text": "A", "style": "h" }, { "type": "text", "text": "B", "style": "h" } ] } }
            """;
        DocumentTemplate template = DocumentTemplate.Parse(json);
        var plain = (Column)template.Bind(Resources(new TemplateTheme()), new TemplateData()).Content;
        var themed = (Column)template.Bind(Resources(new TemplateTheme().SetFont("heading", "serif")), new TemplateData()).Content;
        Check("a font role takes the template's default", ((TextBlock)plain.Children[0]).Style.Family == sans);
        Check("the application's theme maps the role to another font", ((TextBlock)themed.Children[0]).Style.Family == serif);
        Equal("two themes give the same elements in the same order", string.Join(",", plain.Children.Select(c => ((TextBlock)c).Text)), string.Join(",", themed.Children.Select(c => ((TextBlock)c).Text)));
        Throws<InvalidDataException>("an unknown font role", () => DocumentTemplate.Parse(json.Replace("@heading", "@body")).Bind(Resources(new TemplateTheme()), new TemplateData()));
        Throws<InvalidDataException>("a role for a font the application does not supply", () => template.Bind(Resources(new TemplateTheme().SetFont("heading", "mono")), new TemplateData()));

        // A theme as data, in the form of a template's "theme" block, and back.
        TemplateTheme stored = TemplateTheme.Parse("""{ "colors": { "primary": "#19416e", "muted": [0.5, 0.5, 0.5] }, "sizes": { "heading": 18, "gap": "4mm" }, "fonts": { "heading": "serif" } }""");
        Check("a stored theme reads its colours, sizes and fonts", stored.Colors.Count == 2 && stored.Sizes.Count == 2 && stored.Fonts.Single().Value == "serif");
        TemplateTheme again = TemplateTheme.Parse(stored.ToJson());
        Equal("a theme written and read again is the same", stored.ToJson(), again.ToJson());
        Check("sizes are written in points", stored.ToJson().Contains("\"gap\": " + Unit.Mm(4).ToString("R", System.Globalization.CultureInfo.InvariantCulture)), stored.ToJson());
        Throws<InvalidDataException>("a stored theme with an unknown key", () => TemplateTheme.Parse("""{ "colours": {} }"""));
        Throws<InvalidDataException>("a stored theme that is not JSON", () => TemplateTheme.Parse("{"));
        try { TemplateTheme.Parse("""{ "sizes": { "gap": "4 cm" } }"""); }
        catch (InvalidDataException e) { Check("a stored theme's mistake has its path", e.Message.Contains("$.sizes.gap"), e.Message); }

        // Structure stays out of the theme: whole numbers take no "@name".
        var r = Resources(new TemplateTheme().SetSize("n", 2));
        Throws<InvalidDataException>("a span's columns take no theme size", () => DocumentTemplate.Parse(
            """{"version":1,"styles":{"b":{"font":"sans"}},"content":{"type":"table","textStyle":"b","columns":[{"width":"*"},{"width":"*"}],"rows":[{"cells":[{"type":"columnSpan","columns":"@n","content":{"type":"spacer","height":1}}]}]}}""").Bind(r, new TemplateData()));
        Throws<InvalidDataException>("a row's keepWithNext takes no theme size", () => DocumentTemplate.Parse(
            """{"version":1,"styles":{"b":{"font":"sans"}},"content":{"type":"table","textStyle":"b","columns":[{"width":"*"}],"rows":[{"style":{"keepWithNext":"@n"},"cells":["x"]}]}}""").Bind(r, new TemplateData()));
    }

    private const string Themed = """
        { "version": 1,
          "theme": { "colors": { "primary": "#ff0000", "muted": [0.5, 0.5, 0.5] }, "sizes": { "heading": 18, "gap": "4mm" } },
          "styles": { "h1": { "font": "sans", "size": "@heading", "ink": "@primary", "bold": true } },
          "content": { "type": "column", "spacing": "@gap", "children": [
            { "type": "text", "text": "Title", "style": "h1" },
            { "type": "rule", "color": "@muted", "thickness": 1 } ] } }
        """;

    private static void Themes()
    {
        var doc = new PdfDocument();
        FlowDocument flow = DocumentTemplate.Parse(Themed).Bind(Resources(doc), new TemplateData());
        var column = (Column)flow.Content;
        var title = (TextBlock)column.Children[0];
        Equal("the template's own size", 18.0, title.Style.Size);
        Equal("the template's own colour", new Color(1, 0, 0), title.Style.Ink);
        Equal("a theme size as a spacing", Unit.Mm(4), column.Spacing);
        Equal("a theme colour as numbers", new Color(0.5, 0.5, 0.5), ((Rule)column.Children[1]).Color);

        // The application's theme wins where it names the same value, and the template's fills the rest.
        var tenant = new TemplateTheme().SetColor("primary", new Color(0, 0, 1)).SetSize("heading", 24);
        TemplateResources resources = Resources(new PdfDocument());
        resources.Theme = tenant;
        var branded = (Column)DocumentTemplate.Parse(Themed).Bind(resources, new TemplateData()).Content;
        Equal("the application's colour wins", new Color(0, 0, 1), ((TextBlock)branded.Children[0]).Style.Ink);
        Equal("the application's size wins", 24.0, ((TextBlock)branded.Children[0]).Style.Size);
        Equal("the template's other values stay", Unit.Mm(4), branded.Spacing);

        // Only the application's theme: a template without one of its own.
        string bare = Themed.Replace("\"theme\": { \"colors\": { \"primary\": \"#ff0000\", \"muted\": [0.5, 0.5, 0.5] }, \"sizes\": { \"heading\": 18, \"gap\": \"4mm\" } },", "");
        TemplateResources full = Resources(new PdfDocument());
        full.Theme = new TemplateTheme().SetColor("primary", new Color(0, 0.5, 0)).SetColor("muted", new Color(0.2, 0.2, 0.2)).SetSize("heading", 12).SetSize("gap", 3);
        var applied = (Column)DocumentTemplate.Parse(bare).Bind(full, new TemplateData()).Content;
        Equal("a theme from the application alone", 12.0, ((TextBlock)applied.Children[0]).Style.Size);

        Throws<InvalidDataException>("a colour the theme does not name", () => DocumentTemplate.Parse(Themed.Replace("\"@muted\"", "\"@accent\"")).Bind(Resources(new PdfDocument()), new TemplateData()));
        Throws<InvalidDataException>("a size the theme does not name", () => DocumentTemplate.Parse(Themed.Replace("\"@gap\"", "\"@wide\"")).Bind(Resources(new PdfDocument()), new TemplateData()));
        Throws<InvalidDataException>("a theme reference with no theme", () => DocumentTemplate.Parse(bare).Bind(Resources(new PdfDocument()), new TemplateData()));
        Throws<InvalidDataException>("a theme colour that is not a colour", () => DocumentTemplate.Parse(Themed.Replace("\"#ff0000\"", "\"red\"")).Bind(Resources(new PdfDocument()), new TemplateData()));
        try
        {
            DocumentTemplate.Parse(Themed.Replace("\"@muted\"", "\"@accent\"")).Bind(Resources(new PdfDocument()), new TemplateData());
        }
        catch (InvalidDataException e)
        {
            Check("the message names the place and what the theme has", e.Message.Contains("$.content.children[1].color") && e.Message.Contains("muted, primary"), e.Message);
        }

        // The page's own size takes no theme size; its margins do.
        TemplateResources paged = Resources(new PdfDocument());
        paged.Theme = new TemplateTheme().SetSize("side", 500).SetSize("margin", 30);
        Throws<InvalidDataException>("a theme size as the page's width is refused", () => DocumentTemplate.Parse(
            """{"version":1,"page":{"width":"@side","height":800},"content":{"type":"spacer","height":1}}""").Bind(paged, new TemplateData()));
        FlowDocument margined = DocumentTemplate.Parse(
            """{"version":1,"page":{"size":"A4","margins":"@margin"},"content":{"type":"spacer","height":1}}""").Bind(paged, new TemplateData());
        Equal("a theme size as the margins is taken", 30.0, margined.Margins.Left);

        Throws<ArgumentException>("a theme name that is not a name", () => new TemplateTheme().SetColor("a b", Color.Black));
        Throws<ArgumentOutOfRangeException>("a negative theme size", () => new TemplateTheme().SetSize("x", -1));
        Throws<ArgumentOutOfRangeException>("a theme colour out of range", () => new TemplateTheme().SetColor("x", new Color(2, 0, 0)));
        Equal("the theme lists its values in name order", "muted,primary",
            string.Join(",", new TemplateTheme().SetColor("primary", Color.Black).SetColor("muted", Color.Black).Colors.Select(c => c.Key)));
    }

    private const string Letter = """
        { "version": 1,
          "styles": { "body": { "font": "sans", "size": 10 } },
          "parts": {
            "address": { "type": "column", "children": [
              { "type": "text", "text": "{{name}}", "style": "body" },
              { "type": "text", "text": "{{street}}", "style": "body" } ] },
            "unused": { "type": "text", "text": "{{neverGiven}}", "style": "body" } },
          "footer": { "type": "part", "name": "company" },
          "content": { "type": "column", "children": [
            { "type": "part", "name": "address", "with": { "name": "{{sellerName}}", "street": "Satamakatu 1" } },
            { "type": "part", "name": "address", "with": { "name": "{{buyerName}}", "street": "{{buyerStreet}}" } } ] } }
        """;

    private static void Parts()
    {
        var doc = new PdfDocument();
        TemplateResources resources = Resources(doc).AddPart("company", """{ "type": "text", "text": "Arkki Oy · page {{page}} of {{pages}}", "style": "body" }""");
        var data = new TemplateData().Set("sellerName", "Arkki Oy").Set("buyerName", "Maija Meikäläinen").Set("buyerStreet", "Kauppatie 2");
        DocumentTemplate template = DocumentTemplate.Parse(Letter);
        template.Validate(resources);
        FlowDocument flow = template.Bind(resources, data);
        flow.RenderTo(doc);
        string text = PdfReader.Open(doc.ToArray()).ExtractText(0);
        Check("a part is filled with its own values each time it is used",
            text.Contains("Arkki Oy\nSatamakatu 1") && text.Contains("Maija Meikäläinen\nKauppatie 2"), text);
        Check("an application part in the footer sees the page", text.Contains("page 1 of 1"), text);

        // The template's own part of the same name comes first.
        string own = Letter.Replace("\"unused\":", "\"company\": { \"type\": \"text\", \"text\": \"Own footer\", \"style\": \"body\" }, \"unused\":");
        var doc2 = new PdfDocument();
        TemplateResources r2 = Resources(doc2).AddPart("company", """{ "type": "text", "text": "Shared footer", "style": "body" }""");
        DocumentTemplate.Parse(own).Bind(r2, data).RenderTo(doc2);
        string text2 = PdfReader.Open(doc2.ToArray()).ExtractText(0);
        Check("the template's own part wins over the application's", text2.Contains("Own footer") && !text2.Contains("Shared footer"), text2);

        // Parts may use parts, and a part may use the theme.
        var doc3 = new PdfDocument();
        TemplateResources r3 = Resources(doc3)
            .AddPart("signature", """{ "type": "column", "children": [ { "type": "part", "name": "line" }, { "type": "text", "text": "{{who}}", "style": "body" } ] }""")
            .AddPart("line", """{ "type": "rule", "color": "@ink", "thickness": 0.5 }""");
        r3.Theme = new TemplateTheme().SetColor("ink", new Color(0, 0, 0.5));
        string signing = """
            { "version": 1, "styles": { "body": { "font": "sans", "size": 10 } },
              "content": { "type": "part", "name": "signature", "with": { "who": "Signer" } } }
            """;
        var signature = (Column)DocumentTemplate.Parse(signing).Bind(r3, new TemplateData()).Content;
        Equal("a part inside a part takes the application's theme", new Color(0, 0, 0.5), ((Rule)signature.Children[0]).Color);
    }

    private static void Mistakes()
    {
        TemplateResources resources = Resources(new PdfDocument());
        var data = new TemplateData().Set("sellerName", "a").Set("buyerName", "b").Set("buyerStreet", "c");
        void Refused(string what, string json, string expected, TemplateResources? r = null)
        {
            try
            {
                DocumentTemplate.Parse(json).Bind(r ?? resources, data);
                Check(what, false, "no exception");
            }
            catch (InvalidDataException e)
            {
                Check(what, e.Message.Contains(expected), e.Message);
            }
        }

        Refused("a missing part is named, with what there is", Letter, "no part is named 'company'");
        Refused("a part that uses itself", Letter.Replace("\"footer\": { \"type\": \"part\", \"name\": \"company\" },", "")
            .Replace("{ \"type\": \"text\", \"text\": \"{{street}}\", \"style\": \"body\" }", "{ \"type\": \"part\", \"name\": \"address\" }"), "uses itself: address → address");
        Refused("a mistake inside a part says where in the part", Letter.Replace("\"footer\": { \"type\": \"part\", \"name\": \"company\" },", "")
            .Replace("\"{{street}}\", \"style\": \"body\"", "\"{{street}}\", \"style\": \"nope\""), "$.parts.address.children[1].style");
        Refused("a part that is not an object", Letter.Replace("\"unused\": {", "\"unused\": 5, \"x\": {"), "a part is one element");

        TemplateResources broken = Resources(new PdfDocument()).AddPart("company", """{ "type": "text", "txt": "x", "style": "body" }""");
        Refused("a mistake in an application part names the part", Letter, "part 'company'", broken);

        // Validate reads every part the template defines, also one nothing uses.
        string badUnused = Letter.Replace("\"footer\": { \"type\": \"part\", \"name\": \"company\" },", "").Replace("\"{{neverGiven}}\", \"style\": \"body\"", "\"x\", \"style\": \"missing\"");
        Throws<InvalidDataException>("validation finds a mistake in an unused part", () => DocumentTemplate.Parse(badUnused).Validate(resources));

        Throws<InvalidDataException>("an application part that is not JSON", () => new TemplateResources().AddPart("p", "{ nope"));
        Throws<InvalidDataException>("an application part that is not an object", () => new TemplateResources().AddPart("p", "[1]"));
        Throws<ArgumentException>("an application part added twice", () => new TemplateResources().AddPart("p", "{}").AddPart("p", "{}"));
        Throws<ArgumentException>("an application part with a bad name", () => new TemplateResources().AddPart("a b", "{}"));

        // Parts that multiply are bounded like repeats.
        string bomb = """
            { "version": 1, "styles": { "body": { "font": "sans", "size": 10 } },
              "parts": {
                "p0": { "type": "text", "text": "x", "style": "body" },
                "p1": { "type": "column", "children": [ {"type":"part","name":"p0"}, {"type":"part","name":"p0"}, {"type":"part","name":"p0"}, {"type":"part","name":"p0"}, {"type":"part","name":"p0"}, {"type":"part","name":"p0"}, {"type":"part","name":"p0"}, {"type":"part","name":"p0"} ] },
                "p2": { "type": "column", "children": [ {"type":"part","name":"p1"}, {"type":"part","name":"p1"}, {"type":"part","name":"p1"}, {"type":"part","name":"p1"}, {"type":"part","name":"p1"}, {"type":"part","name":"p1"}, {"type":"part","name":"p1"}, {"type":"part","name":"p1"} ] },
                "p3": { "type": "column", "children": [ {"type":"part","name":"p2"}, {"type":"part","name":"p2"}, {"type":"part","name":"p2"}, {"type":"part","name":"p2"}, {"type":"part","name":"p2"}, {"type":"part","name":"p2"}, {"type":"part","name":"p2"}, {"type":"part","name":"p2"} ] },
                "p4": { "type": "column", "children": [ {"type":"part","name":"p3"}, {"type":"part","name":"p3"}, {"type":"part","name":"p3"}, {"type":"part","name":"p3"}, {"type":"part","name":"p3"}, {"type":"part","name":"p3"}, {"type":"part","name":"p3"}, {"type":"part","name":"p3"} ] },
                "p5": { "type": "column", "children": [ {"type":"part","name":"p4"}, {"type":"part","name":"p4"}, {"type":"part","name":"p4"}, {"type":"part","name":"p4"}, {"type":"part","name":"p4"}, {"type":"part","name":"p4"}, {"type":"part","name":"p4"}, {"type":"part","name":"p4"} ] },
                "p6": { "type": "column", "children": [ {"type":"part","name":"p5"}, {"type":"part","name":"p5"}, {"type":"part","name":"p5"}, {"type":"part","name":"p5"}, {"type":"part","name":"p5"}, {"type":"part","name":"p5"}, {"type":"part","name":"p5"}, {"type":"part","name":"p5"} ] } },
              "content": { "type": "part", "name": "p6" } }
            """;
        Refused("parts that multiply past the element limit are refused", bomb, "a part used in a part");

        // A mistake in an application's part says where the part is used.
        TemplateResources shared = Resources(new PdfDocument()).AddPart("company", """{ "type": "text", "text": "x", "style": "nope" }""");
        Refused("a mistake in an application's part names where it is used", Letter, "The part is used at $.footer", shared);

        // A part used in its own table's carried-forward row: read in a scope of its own, which once forgot what it was in.
        string carried = """
            {"version":1,"styles":{"b":{"font":"sans"}},
             "parts":{"p":{"type":"table","textStyle":"b","columns":[{"width":"*"}],"rows":[],
               "carriedForward":{"cells":[{"type":"part","name":"p"}]}}},
             "content":{"type":"part","name":"p"}}
            """;
        Refused("a part in its own carried-forward row is refused", carried, "uses itself");
        Throws<InvalidDataException>("and so is validating it", () => DocumentTemplate.Parse(carried).Validate(resources));

        // A value given twice to a part is refused, as a key given twice is everywhere else.
        Refused("a part's value given twice", Letter.Replace("\"with\": { \"name\": \"{{sellerName}}\",", "\"with\": { \"name\": \"{{sellerName}}\", \"name\": \"x\","), "given twice",
            Resources(new PdfDocument()).AddPart("company", """{ "type": "text", "text": "x", "style": "body" }"""));

        // The rows between pages are read again on every page while rendering, each under limits of its own: a long
        // document does not run out of the binding's budget halfway through its pages.
        var budgetDoc = new PdfDocument();
        TemplateResources budgetResources = Resources(budgetDoc);
        var carriedTable = (Table)DocumentTemplate.Parse("""
            {"version":1,"styles":{"b":{"font":"sans"}},"content":{"type":"table","textStyle":"b","columns":[{"width":"*"}],
             "rows":[{"cells":["x"]}],"carriedForward":{"cells":[{"type":"text","text":"Carried forward","style":"b"}]}}}
            """).Bind(budgetResources, new TemplateData()).Content;
        bool lasted = true;
        try { for (int i = 0; i < 260_000; i++) carriedTable.Footer!(new TablePart(0, 1, false)); }
        catch (InvalidDataException) { lasted = false; }
        Check("a carried-forward row built for 260 000 pages stays within its own limits", lasted);

        // A part meant for the footer, with page numbers, validates.
        string footer = """
            {"version":1,"styles":{"b":{"font":"sans","size":9}},
             "parts":{"foot":{"type":"text","text":"Page {{page}} of {{pages}}","style":"b"}},
             "footer":{"type":"part","name":"foot"},
             "content":{"type":"text","text":"Body","style":"b"}}
            """;
        DocumentTemplate.Parse(footer).Validate(resources);
        Check("a footer part with page numbers validates", true);
        Refused("the same part in the content is still refused", footer.Replace("\"content\":{\"type\":\"text\",\"text\":\"Body\",\"style\":\"b\"}", "\"content\":{\"type\":\"part\",\"name\":\"foot\"}"), "header and the footer");
    }
}
