using Arkki.Pdf;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;
using static Arkki.Tests.HandMadePdf;

namespace Arkki.Tests;

/// <summary>The report of scripts, launches, links and files in a document.</summary>
internal static class ActiveContentTests
{
    public static void Run()
    {
        Places();
        Kinds();
        Chains();
        Hidden();
        Nothing();
        Damaged();
        Oversized();
        FuzzTests.RunOn("active content", [Loaded()], data => PdfReader.Open(data).GetActiveContent().Items.ToList().ForEach(i => i.ToString()));
    }

    /// <summary>One page with these entries; more objects are numbered from 4.</summary>
    private static byte[] Doc(string catalog, string page = "", params string[] more) => Build([
        $"<< /Type /Catalog /Pages 2 0 R {catalog} >>", Pages(3), $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] {page} >>", .. more]);

    private static PdfActiveContent Report(byte[] file) => PdfReader.Open(file).GetActiveContent();

    private static string Show(byte[] file) => string.Join("\n", Report(file).Items);

    /// <summary>Something in every place.</summary>
    private static byte[] Loaded() => Doc(
        "/OpenAction 4 0 R /AA << /WC << /S /Named /N /Print >> >> /Outlines 5 0 R /AcroForm 7 0 R " +
        "/Names << /JavaScript << /Names [(start) 4 0 R] >> /EmbeddedFiles << /Names [(a) 10 0 R] >> >>",
        "/AA << /O << /S /JavaScript /JS (go) >> /C << /S /Hide >> >> /Annots [8 0 R 9 0 R 12 0 R]",
        "<< /S /JavaScript /JS 13 0 R >>",
        "<< /First 6 0 R >>",
        "<< /Title (Web) /A << /S /URI /URI (https://example.com/) >> >>",
        "<< /Fields [<< /T (order) /Kids [8 0 R] >>] /XFA [(x) 13 0 R] >>",
        "<< /Type /Annot /Subtype /Widget /T (total) /Rect [0 0 9 9] /AA << /C << /S /JavaScript /JS (sum) >> >> >>",
        "<< /Type /Annot /Subtype /Link /Rect [0 0 9 9] /A << /S /Launch /Win << /F (cmd.exe) /P (/c dir) >> >> >>",
        "<< /Type /Filespec /UF (invoice.xml) /EF << /F 11 0 R >> >>",
        Stream("/Type /EmbeddedFile", "<x/>"),
        "<< /Type /Annot /Subtype /FileAttachment /Rect [0 0 9 9] /FS << /F (tool.exe) /EF << /F 11 0 R >> >> >>",
        Stream("", "app.alert(1)"));

    private static void Places()
    {
        Equal("every place, in the documented order", """
            JavaScript in document, when the document is opened: 12 characters
            Named in document, when the document is closed: Print
            JavaScript in script list "start", when the document is opened: 12 characters
            EmbeddedFile in attachments: invoice.xml
            XFA in form
            JavaScript in form field "order.total" (page index 0), when a value is calculated: 3 characters
            JavaScript in page (page index 0), when the page is opened: 2 characters
            Hide in page (page index 0), when the page is closed
            Launch in annotation (page index 0): cmd.exe /c dir
            FileAttachment in annotation (page index 0): tool.exe
            URI in bookmark "Web": https://example.com/
            """.ReplaceLineEndings("\n"), Show(Loaded()));
        PdfActiveContent report = Report(Loaded());
        Check("the flags", report is { HasJavaScript: true, HasLaunchActions: true, HasExternalLinks: true, HasEmbeddedFiles: true, RunsOnOpen: true, IsComplete: true });
        Equal("what runs on opening", 3, report.Items.Count(i => i.RunsOnOpen));
        Check("one kind at a time", report.Has(PdfActiveContentKind.XfaForm) && !report.Has(PdfActiveContentKind.Movie));
        Equal("reading twice gives the same", Show(Loaded()), Show(Loaded()));
    }

    private static string Action(string action) => Show(Doc("", $"/Annots [<< /Subtype /Link /Rect [0 0 9 9] /A << {action} >> >>]")).Replace(" in annotation (page index 0)", "");

    private static void Kinds()
    {
        Equal("submit", "SubmitForm: https://example.com/in", Action("/S /SubmitForm /F << /FS /URL /F (https://example.com/in) >>"));
        Equal("import", "ImportData: data.fdf", Action("/S /ImportData /F (data.fdf)"));
        Equal("reset", "ResetForm", Action("/S /ResetForm"));
        Equal("a remote file", "GoToR: other.pdf", Action("/S /GoToR /F (other.pdf) /D [0 /Fit]"));
        Equal("an embedded file", "GoToE", Action("/S /GoToE /T << /R /C >>"));
        Equal("sound and film", "Sound|Movie", Action("/S /Sound") + "|" + Action("/S /Movie"));
        Equal("a rendition from outside, with a script", "JavaScript: 2 characters\nRendition: https://example.com/v.mp4",
            Action("/S /Rendition /JS (ab) /R << /S /MR /C << /S /MCD /D << /F (https://example.com/v.mp4) >> >> >>"));
        Equal("a kind of its own", "SetOCGState", Action("/S /SetOCGState /State []"));
        Equal("a launch on any system", "Launch: run.sh", Action("/S /Launch /F (run.sh)"));

        var media = Report(Doc("", "/Annots [<< /Subtype /RichMedia /RichMediaSettings << /Activation << /Condition /PV >> >> >> << /Subtype /Movie /Movie << /F (a.avi) >> >> << /Subtype /Sound >> << /Subtype /3D >>]"));
        Equal("media annotations", "RichMedia,Movie,Sound,RichMedia", string.Join(",", media.Items.Select(i => i.Kind)));
        Check("media that starts by itself", media.Items[0].RunsOnOpen && !media.Items[1].RunsOnOpen && media.Items[1].Detail == "a.avi");
        Equal("a stream kept elsewhere", "Stream in object 4: http://example.com/x", Show(Doc("", "", Stream("/F << /FS /URL /F (http://example.com/x) >>", ""))));
        Check("a script in an address counts as a script", Report(Doc("", "/Annots [<< /Subtype /Link /A << /S /URI /URI ( java\\nScript:x) >> >>]")).HasJavaScript);
        Check("an ordinary address does not", !Report(Doc("", "/Annots [<< /Subtype /Link /A << /S /URI /URI (https://javascript:x) >> >>]")).HasJavaScript);
    }

    private static void Chains()
    {
        Equal("a chain and a list of actions", "URI: a\nResetForm\nJavaScript: 1 characters\nURI: b",
            Action("/S /URI /URI (a) /Next [<< /S /ResetForm /Next << /S /JavaScript /JS (x) >> >> << /S /URI /URI (b) >>]"));
        Equal("an action hung on a harmless one", "Launch: x", Action("/S /GoTo /D [3 0 R /Fit] /Next << /S /Launch /F (x) >>"));
        Equal("a chain that bites its tail", 2, Report(Doc("/OpenAction 4 0 R", "", "<< /S /Hide /Next 5 0 R >>", "<< /S /ResetForm /Next [4 0 R 5 0 R] >>")).Items.Count);
        Equal("one action used in two places is told twice", 2, Report(Doc("/OpenAction 4 0 R", "/AA << /O 4 0 R >>", "<< /S /Hide >>")).Items.Count);
    }

    private static void Hidden()
    {
        Equal("names written with escapes", "JavaScript in document, when the document is opened: 1 characters",
            Show(Doc("/Open#41ction << /#53 /Java#53cript /J#53 (x) >>")));
        Equal("a script where no viewer should look", "JavaScript in object 1: 1 characters", Show(Doc("/PieceInfo << /X [<< /S /JavaScript /JS (x) >>] >>")));
        Equal("a file attached to a page", "EmbeddedFile in object 3: a.exe", Show(Doc("", "/AF [<< /F (a.exe) /EF << /F 4 0 R >> >>]", Stream("", "x"))));
        Equal("a 3D model's start script", "OnInstantiate in object 4: 2 characters", Show(Doc("", "", Stream("/Type /3D /OnInstantiate 5 0 R", ""), Stream("", "ab"))));
        Equal("in an object no one refers to", "Launch in object 4: x", Show(Doc("", "", "<< /S /Launch /F (x) >>")));
    }

    private static void Nothing()
    {
        PdfActiveContent plain = Report(Doc("/OpenAction [3 0 R /Fit]", "/Annots [<< /Subtype /Link /Dest [3 0 R /Fit] >> << /Subtype /Link /A << /S /GoTo /D [3 0 R /Fit] >> >>]",
            "<< /Type /StructElem /S /Sound >>", "<< /Type /StructElem /S /Link /URI (x) >>"));
        Check("jumps inside the document and its structure are nothing", plain.Items.Count == 0 && plain.IsComplete, string.Join("\n", plain.Items));
        Check("no flag is set", plain is { HasJavaScript: false, HasLaunchActions: false, HasExternalLinks: false, HasEmbeddedFiles: false, RunsOnOpen: false });
        var doc = new PdfDocument();
        doc.AddPage();
        doc.Attach("a.xml", "<x/>"u8.ToArray());
        Equal("a file Arkki attaches is told once", "EmbeddedFile in attachments: a.xml", Show(doc.ToArray()));
    }

    private static void Damaged()
    {
        PdfActiveContent odd = Report(Doc("/OpenAction 12 /AA 5 /Names << /JavaScript [1 2] >> /AcroForm << /Fields [1 99 0 R (x)] /XFA 3 >> /Outlines 99 0 R", "/AA [1] /Annots << >>"));
        Check("entries of the wrong kind are nothing", odd.Items.Count == 0 && odd.IsComplete);
        Equal("actions without what they need are still told", "JavaScript|URI|Launch", Action("/S /JavaScript") + "|" + Action("/S /URI") + "|" + Action("/S /Launch"));

        PdfActiveContent broken = Report(Doc("/OpenAction << /S /JavaScript /JS 4 0 R /Next << /S /Hide >> >>", "", Stream("/Filter /NoSuchFilter", "x")));
        Check("a script that cannot be read is told, the rest is read, and the report says so", broken.Items.Count == 2 && !broken.IsComplete);

        // An object that is not where the cross-reference says: the report must not look clean.
        string text = System.Text.Encoding.Latin1.GetString(Doc("", "/AA 4 0 R", "<< /O << /S /JavaScript /JS (x) >> >>"));
        Check("a file with an unreadable object is not told complete", !Report(System.Text.Encoding.Latin1.GetBytes(text.Replace("4 0 obj", "9 0 obj"))).IsComplete);
        byte[] cut = Loaded()[..^400];
        bool ends;
        try { Report(cut); ends = true; }
        catch (InvalidDataException) { ends = true; }
        Check("a truncated file ends in an answer or a refusal", ends);
    }

    private static void Oversized()
    {
        string many = string.Concat(Enumerable.Repeat("<</A 4 0 R>>", 2_000));
        string chain = string.Concat(Enumerable.Repeat("<</S/Hide>>", 2_000));
        PdfActiveContent flood = Report(Doc("", $"/Annots [{many}]", $"<< /S /Hide /Next [{chain}] >>"));
        Check("four million findings end at a hundred thousand, and the report says so", flood.Items.Count == 100_000 && !flood.IsComplete);

        // One script of 4 MB behind thousands of actions is decoded once.
        string users = string.Concat(Enumerable.Repeat("<</A<</S/JavaScript/JS 4 0 R>>>>", 5_000));
        PdfReader reader = PdfReader.Open(Doc("", $"/Annots [{users}]", Stream("", new string('x', 4_000_000))), new PdfReaderOptions { MaxTotalDecodedBytes = 10_000_000 });
        Equal("a script behind five thousand actions", 5_000, reader.GetActiveContent().Items.Count(i => i.Detail == "4000000 characters"));
        Throws<InvalidDataException>("a limit the application set is not swallowed",
            () => PdfReader.Open(Doc("", "/AA << /O << /S /JavaScript /JS 4 0 R >> >>", Stream("", new string('x', 5_000))), new PdfReaderOptions { MaxTotalDecodedBytes = 1_000 }).GetActiveContent());
        string name = new('n', 1 << 20);
        PdfActiveContent named = Report(Doc("/AcroForm << /Fields [4 0 R] >>", "", $"<< /T ({name}) /Kids [{string.Concat(Enumerable.Repeat("<</A<</S/Hide>>/T(k)>>", 20_000))}] >>"));
        Check("a field name of a megabyte is cut", named.Items.Count == 20_000 && named.Items.All(i => i.Name!.Length <= 1003));
    }
}
