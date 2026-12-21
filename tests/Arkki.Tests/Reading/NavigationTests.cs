using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;
using static Arkki.Tests.HandMadePdf;

namespace Arkki.Tests;

/// <summary>Page labels, named destinations and page boxes: reading them, and keeping the first two when a file is opened and saved.</summary>
internal static class NavigationTests
{
    public static void Run()
    {
        Labels();
        DamagedLabels();
        Destinations();
        DamagedDestinations();
        Boxes();
        OpenKeepsThem();
        FuzzTests.RunOn("page labels and destinations", [Book()], data =>
        {
            PdfReader reader = PdfReader.Open(data);
            reader.GetPageLabels();
            reader.GetNamedDestinations();
            for (int i = 0; i < Math.Min(reader.PageCount, 10); i++) reader.GetPageBoxes(i);
            if (reader.PageCount > 0) PdfDocument.Open(data).ToArray(); // saving a document without pages is refused
        });
    }

    /// <summary>A document of blank pages with these entries in its catalog; more objects are numbered after the pages.</summary>
    private static byte[] Doc(int pages, string catalog, params string[] more) => Build([
        $"<< /Type /Catalog /Pages 2 0 R {catalog} >>", Pages([.. Enumerable.Range(3, pages)]),
        .. Enumerable.Range(0, pages).Select(i => $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /N {i} >>"), .. more]);

    /// <summary>A book: two pages of preface, two chapters and an appendix, with names of both kinds.</summary>
    private static byte[] Book() => Doc(5,
        "/PageLabels << /Nums [0 << /S /r >> 2 << /S /D >> 4 << /S /D /P (A-) /St 7 >>] >> " +
        "/Dests << /old#20one [5 0 R /XYZ 20 700 0] >> /Names << /Dests 8 0 R >>",
        "<< /Kids [9 0 R 10 0 R] >>",
        "<< /Limits [(chapter-1) (chapter-2)] /Names [(chapter-1) [5 0 R /FitH 750] (chapter-2) << /D [6 0 R /Fit] >>] >>",
        "<< /Limits [<FEFF00E4> <FEFF00E4>] /Names [<FEFF00E4> 11 0 R] >>",
        "[7 0 R /FitR 10 20 300 500]");

    private static string Labels(byte[] file) => PdfReader.Open(file).GetPageLabels() is { } l ? string.Join("|", l) : "none";

    private static string Named(byte[] file) => string.Join("|", PdfReader.Open(file).GetNamedDestinations().Select(d => $"{d.Name}@{d.PageIndex}:{d.Left},{d.Top}"));

    private static void Labels()
    {
        Equal("no labels", "none", Labels(Doc(2, "")));
        Equal("the labels of a book", "i|ii|1|2|A-7", Labels(Book()));
        Equal("roman numbers", "XLIX|MCMXCIX", Labels(Doc(2, "/PageLabels << /Nums [0 << /S /R /St 49 >> 1 << /S /R /St 1999 >>] >>")));
        Equal("letters go on by doubling", "z|aa|AAA", Labels(Doc(3, "/PageLabels << /Nums [0 << /S /a /St 26 >> 2 << /S /A /St 53 >>] >>")));
        Equal("a prefix alone, and nothing at all", "Cover|", Labels(Doc(2, "/PageLabels << /Nums [0 << /P (Cover) >> 1 << >>] >>")));
        Equal("a prefix in UTF-16", "ä1", Labels(Doc(1, "/PageLabels << /Nums [0 << /P <FEFF00E4> /S /D >>] >>")));
        Equal("a tree with kids", "1|2|a", Labels(Doc(3, "/PageLabels << /Kids [6 0 R 7 0 R] >>", "<< /Nums [0 << /S /D >>] >>", "<< /Nums [2 << /S /a >>] >>")));
        Equal("reading twice gives the same", Labels(Book()), Labels(Book()));
        var py = External.PyPdf(Book(), "print('|'.join(pypdf.PdfReader(sys.argv[1]).page_labels))");
        if (py is not null) Check("pypdf reads the same labels", py.Contains("i|ii|1|2|A-7"), py);
    }

    private static void DamagedLabels()
    {
        Equal("not a tree", "none", Labels(Doc(1, "/PageLabels 12")));
        Equal("an empty tree", "none", Labels(Doc(1, "/PageLabels << /Nums [] >>")));
        Equal("ranges for pages that are not there", "none", Labels(Doc(1, "/PageLabels << /Nums [-1 << /S /D >> 7 << /S /D >> 2000000000 << /S /r >>] >>")));
        Equal("the first page is missing from the ranges", "1|i", Labels(Doc(2, "/PageLabels << /Nums [1 << /S /r >>] >>")));
        Equal("an unknown style is no number", "x", Labels(Doc(1, "/PageLabels << /Nums [0 << /S /Q /P (x) >>] >>")));
        Equal("a start below one", "1", Labels(Doc(1, "/PageLabels << /Nums [0 << /S /D /St -4 >>] >>")));
        Equal("a number no one can write in roman", "2147483647|2147483647", Labels(Doc(2, "/PageLabels << /Nums [0 << /S /R /St 2147483647 >>] >>")));
        Equal("nor in letters", "2000000000", Labels(Doc(1, "/PageLabels << /Nums [0 << /S /a /St 2000000000 >>] >>")));
        Equal("a prefix of a megabyte is left out", "1", Labels(Doc(1, $"/PageLabels << /Nums [0 << /S /D /P ({new string('x', 1 << 20)}) >>] >>")));
        Equal("a tree that is its own kid", "1", Labels(Doc(1, "/PageLabels 4 0 R", "<< /Nums [0 << /S /D >>] /Kids [4 0 R 4 0 R] >>")));
        byte[] cut = Book()[..^200];
        Check("a truncated file ends in an answer or a refusal", Answers(() => Labels(cut)) && Answers(() => Named(cut)));
    }

    private static bool Answers(Action read)
    {
        try { read(); return true; }
        catch (InvalidDataException) { return true; }
    }

    private static void Destinations()
    {
        Equal("no destinations", 0, PdfReader.Open(Doc(1, "")).GetNamedDestinations().Count);
        Equal("both kinds of names, with their places", "old one@2:20,100|chapter-1@2:,50|chapter-2@3:,|ä@4:10,300", Named(Book()));
        Equal("reading twice gives the same", Named(Book()), Named(Book()));
        byte[] cropped = Build("<< /Type /Catalog /Pages 2 0 R /Dests << /a [3 0 R /XYZ 150 600 null] /b [3 0 R /XYZ 0 900] >> >>", Pages(3),
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /CropBox [100 100 500 700] >>");
        Equal("places are in canvas coordinates, never outside the page's top-left corner", "a@0:50,100|b@0:0,0", Named(cropped));
    }

    private static void DamagedDestinations()
    {
        Equal("names that lead nowhere are listed without a page", "a@:,|b@:,|c@:,|d@:,",
            Named(Doc(1, "/Dests << /a [99 0 R /Fit] /b 12 /c [] /d << /D /d >> >>")));
        Equal("the first of a name counts", "a@0:,|b@1:,", Named(Doc(2, "/Dests << /a [3 0 R /Fit] >> /Names << /Dests << /Names [(a) [4 0 R /Fit] (b) [4 0 R /Fit] (b) [3 0 R /Fit]] >> >>")));
        Equal("a key that is no string, and one without a value", "x@0:,", Named(Doc(1, "/Names << /Dests << /Names [12 [3 0 R] (x) [3 0 R /Fit] (y)] >> >>")));
        Equal("a tree that is its own kid", "x@0:,", Named(Doc(1, "/Names << /Dests 4 0 R >>", "<< /Names [(x) [3 0 R /Fit]] /Kids [4 0 R] >>")));

        // One long name used by a hundred thousand entries: read once, and in no time.
        string many = string.Concat(Enumerable.Repeat("5 0 R [3 0 R /Fit] ", 100_000));
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Equal("a name repeated a hundred thousand times", 1,
            PdfReader.Open(Doc(1, "/Names << /Dests 4 0 R >>", $"<< /Names [{many}] >>", $"({new string('n', 100_000)})")).GetNamedDestinations().Count);
        Check("is read in seconds", clock.Elapsed < TimeSpan.FromSeconds(10), clock.Elapsed.ToString());
    }

    private static PdfPageBoxes BoxesOf(string page, string parent = "") => PdfReader.Open(Build("<< /Type /Catalog /Pages 2 0 R >>",
        $"<< /Type /Pages /Kids [3 0 R] /Count 1 {parent} >>", $"<< /Type /Page /Parent 2 0 R {page} >>")).GetPageBoxes(0);

    private static void Boxes()
    {
        PdfPageBoxes plain = BoxesOf("/MediaBox [0 0 600 800]");
        var sheet = new PdfRectangle(0, 0, 600, 800);
        Check("every box defaults to the media box", plain is { Rotation: 0 } && plain.MediaBox == sheet && plain.CropBox == sheet && plain.BleedBox == sheet && plain.TrimBox == sheet && plain.ArtBox == sheet);

        PdfPageBoxes print = BoxesOf("/CropBox [10 10 590 790] /BleedBox [20 20 580 780] /TrimBox [570 30 30 770]", "/MediaBox [0 0 600 800] /Rotate 90");
        Equal("a print job's boxes, with corners in any order", new PdfRectangle(30, 30, 570, 770), print.TrimBox);
        Equal("bleed box", new PdfRectangle(20, 20, 580, 780), print.BleedBox);
        Equal("the art box defaults to the crop box", new PdfRectangle(10, 10, 590, 790), print.ArtBox);
        Equal("media box and rotation are inherited", (sheet, 90), (print.MediaBox, print.Rotation));
        Equal("on the canvas the crop box starts at the corner", new PdfBox(0, 0, 580, 780), print.ToCanvas(print.CropBox));
        Equal("and the others follow", new PdfBox(20, 20, 540, 740), print.ToCanvas(print.TrimBox));
        Equal("size", (540.0, 740.0), (print.TrimBox.Width, print.TrimBox.Height));

        PdfPageBoxes cut = BoxesOf("/MediaBox [0 0 600 800] /CropBox [-50 100 700 700] /TrimBox [900 900 950 950] /BleedBox [1 2 3] /ArtBox [5 5 5 5]");
        Equal("a box is cut to the media box", new PdfRectangle(0, 100, 600, 700), cut.CropBox);
        Check("a box off the sheet, one of three numbers and an empty one count as missing", cut.TrimBox == cut.CropBox && cut.BleedBox == cut.CropBox && cut.ArtBox == cut.CropBox);
        Equal("no media box at all", new PdfRectangle(0, 0, 612, 792), BoxesOf("").MediaBox);
        Equal("a media box of nonsense", new PdfRectangle(0, 0, 612, 792), BoxesOf("/MediaBox [0 0 0 0]").MediaBox);
        Throws<ArgumentOutOfRangeException>("the boxes of a page that is not there", () => PdfReader.Open(Book()).GetPageBoxes(5));
        Throws<ArgumentOutOfRangeException>("nor of a negative one", () => PdfReader.Open(Book()).GetPageBoxes(-1));
    }

    private static void OpenKeepsThem()
    {
        static byte[] Saved()
        {
            PdfDocument doc = PdfDocument.Open(Book());
            doc.Info.CreationDate = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero); // unset, it takes the clock
            return doc.ToArray();
        }
        byte[] saved = Saved();
        Equal("open and save: labels survive", "i|ii|1|2|A-7", Labels(saved));
        Equal("open and save: names survive", Named(Book()), Named(saved));
        Check("open and save: the same bytes each time", saved.AsSpan().SequenceEqual(Saved()));
        Equal("open and save twice", (Labels(saved), Named(saved)), (Labels(PdfDocument.Open(saved).ToArray()), Named(PdfDocument.Open(saved).ToArray())));
        External.QpdfClean("opened and saved with labels and names", saved);

        PdfDocument edit = PdfDocument.Open(Book());
        edit.RemovePageAt(2);
        edit.MovePage(3, 0);
        edit.AddPage();
        edit.Attach("note.txt", "x"u8.ToArray());
        byte[] edited = edit.ToArray();
        Equal("a page keeps its label when it moves; a new one gets its number", "A-7|i|ii|2|5", Labels(edited));
        Equal("a name follows its page, and goes with it", "chapter-2@3:,|ä@0:10,300", Named(edited));
        Equal("beside an attachment", "note.txt", PdfReader.Open(edited).GetAttachments().Single().Name);
        External.QpdfClean("edited with labels, names and an attachment", edited);

        PdfDocument secret = PdfDocument.Open(Book());
        secret.Encryption = new PdfEncryption("salasana");
        PdfReader opened = PdfReader.Open(secret.ToArray(), "salasana");
        Equal("in an encrypted copy", "i|ii|1|2|A-7", string.Join("|", opened.GetPageLabels()!));
        Equal("names in an encrypted copy", "old one|chapter-1|chapter-2|ä", string.Join("|", opened.GetNamedDestinations().Select(d => d.Name)));

        // A link by name still opens its page in the copy.
        byte[] linked = Build("<< /Type /Catalog /Pages 2 0 R /Names << /Dests << /Names [(there) [4 0 R /Fit]] >> >> >>", Pages(3, 4),
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Annots [<< /Type /Annot /Subtype /Link /Rect [0 0 9 9] /Dest (there) >>] >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] >>");
        PdfReader copy = PdfReader.Open(PdfDocument.Open(linked).ToArray());
        var link = copy.Resolve((copy.Resolve(copy.Pages[0].Dict.Get("Annots")) as PdfArray)!.Items[0]) as PdfDict;
        Equal("a link by name opens its page in the copy", 1, copy.Destinations.Describe(link!.Get("Dest")).PageIndex);
        Check("a file with neither gets neither", !Encoding.Latin1.GetString(PdfDocument.Open(Doc(1, "")).ToArray()).Contains("/PageLabels"));
    }
}
