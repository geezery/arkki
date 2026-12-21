using Arkki.Pdf;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;
using static Arkki.Tests.HandMadePdf;

namespace Arkki.Tests;

/// <summary>Reading a page's annotations: comments, marked text and links.</summary>
internal static class AnnotationTests
{
    public static void Run()
    {
        Comments();
        Links();
        WhatArkkiWrites();
        Damaged();
        Oversized();
        FuzzTests.RunOn("annotations", [Reviewed(), Linked()], data =>
        {
            PdfReader reader = PdfReader.Open(data);
            for (int i = 0; i < Math.Min(reader.PageCount, 10); i++) reader.GetAnnotations(i);
        });
    }

    /// <summary>A file of two pages, the first with this /Annots entry; more objects are numbered from 5.</summary>
    private static byte[] Doc(string annots, params string[] more) => Page("/MediaBox [0 0 600 800]", annots, more);

    private static byte[] Page(string entries, string annots, params string[] more) => Build([
        "<< /Type /Catalog /Pages 2 0 R /Names << /Dests << /Names [(chapter-3) [4 0 R /XYZ 20 700 null]] >> >> >>", Pages(3, 4),
        $"<< /Type /Page /Parent 2 0 R {entries} /Annots {annots} >>", "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] >>", .. more]);

    private static byte[] Reviewed() => Doc("[5 0 R 6 0 R 7 0 R 8 0 R 9 0 R]",
        "<< /Type /Annot /Subtype /Highlight /Rect [50 680 300 712] /QuadPoints [100 712 300 712 100 700 300 700 50 692 120 692 50 680 120 680] " +
            "/C [1 1 0] /F 4 /T (Maija) /Subj (Price) /Contents <FEFF00C4006C00E4> /M (D:20261220101500+02'00') >>",
        "<< /Type /Annot /Subtype /Text /Rect [50 600 70 620] /IRT 5 0 R /T (Ville) /Contents (No.) /M (yesterday) /C [0.5] /Popup 10 0 R >>",
        "<< /Type /Annot /Subtype /Stamp /Rect [0 0 100 50] /F 1023 /C [0 0 0 1] >>",
        "<< /Type /Annot /Subtype /StrikeOut /Rect [10 10 20 20] /IRT 5 0 R /RT /Group /C [] >>",
        "<< /Type /Annot /Subtype /Text /Rect [70 620 50 600] /Open false >>",
        "<< /Type /Annot /Subtype /Popup /Parent 6 0 R /Rect [0 0 9 9] /Open true >>");

    private static byte[] Linked() => Doc("""
        [<< /Subtype /Link /Rect [0 0 10 10] /A << /S /URI /URI (https://example.com/a) >> >>
         << /Subtype /Link /Rect [0 0 10 10] /Dest [4 0 R /FitH 750] >>
         << /Subtype /Link /Rect [0 0 10 10] /A << /S /GoTo /D (chapter-3) >> >>
         << /Subtype /Link /Rect [0 0 10 10] /Dest (missing) >>
         << /Subtype /Link /Rect [0 0 10 10] /A << /S /Launch /F (a.exe) >> >>
         << /Subtype /Link /Rect [0 0 10 10] >>]
        """);

    private static IReadOnlyList<PdfAnnotationInfo> Read(byte[] file) => PdfReader.Open(file).GetAnnotations(0);

    private static string Dump(byte[] file) => string.Join("\n", Read(file).Select(a =>
        $"{a.Kind},{a.Subtype},{a.Bounds},{string.Join(";", a.Boxes)},{a.Contents},{a.Author},{a.Subject},{a.ModifiedText},{a.Modified:O},{a.Color},{a.Flags},{a.IsOpen},{a.ReplyTo},{a.Uri},{a.Destination}"));

    private static void Comments()
    {
        var notes = Read(Reviewed());
        Equal("kinds in the file's order", "Highlight,Text,Other,StrikeOut,Text", string.Join(",", notes.Select(a => a.Kind)));
        PdfAnnotationInfo mark = notes[0];
        Equal("text, author and subject", ("Älä", "Maija", "Price"), (mark.Contents, mark.Author, mark.Subject));
        Equal("bounds on the canvas", new PdfBox(50, 88, 250, 32), mark.Bounds);
        Equal("a box for each line of a highlight", "100,88,200,12|50,108,70,12", string.Join("|", mark.Boxes.Select(b => FormattableString.Invariant($"{b.X},{b.Y},{b.Width},{b.Height}"))));
        Equal("the date as written, and as a date", ("D:20261220101500+02'00'", new DateTimeOffset(2026, 12, 20, 10, 15, 0, TimeSpan.FromHours(2))), (mark.ModifiedText, mark.Modified!.Value));
        Equal("colour and flags", (new Color(1, 1, 0), PdfAnnotationFlags.Print), (mark.Color!.Value, mark.Flags));

        Equal("a reply points at what it answers", 0, notes[1].ReplyTo);
        Check("a date in words is kept as written", notes[1].ModifiedText == "yesterday" && notes[1].Modified is null);
        Check("a note whose pop-up is open", notes[1].IsOpen == true && notes[4].IsOpen == false && mark.IsOpen is null);
        Equal("a grey colour", Color.Gray(0.5), notes[1].Color);
        Equal("another kind keeps its name", "Stamp", notes[2].Subtype);
        Equal("every flag", (PdfAnnotationFlags)1023, notes[2].Flags);
        Equal("CMYK black", Color.Black, notes[2].Color);
        Check("one of a group is no reply, and an empty colour is none", notes[3].ReplyTo is null && notes[3].Color is null);
        Check("no quads: the bounds are the one box, corners in any order", notes[4].Boxes.Count == 1 && notes[4].Boxes[0] == new PdfBox(50, 180, 20, 20));
        Equal("reading twice gives the same", Dump(Reviewed()), Dump(Reviewed()));

        // Coordinates are the canvas's: from the crop box, before the rotation, as for text.
        Equal("on a cropped and turned page", new PdfBox(50, 80, 10, 20),
            Read(Page("/MediaBox [0 0 600 800] /CropBox [100 100 500 700] /Rotate 90", "[<< /Subtype /Square /Rect [150 600 160 620] >>]"))[0].Bounds);
        Equal("a page without annotations", 0, PdfReader.Open(Reviewed()).GetAnnotations(1).Count);
        Throws<ArgumentOutOfRangeException>("a page that is not there", () => PdfReader.Open(Reviewed()).GetAnnotations(2));
        Throws<ArgumentOutOfRangeException>("a negative page", () => PdfReader.Open(Reviewed()).GetAnnotations(-1));
    }

    private static void Links()
    {
        var links = Read(Linked());
        Equal("a web address", "https://example.com/a", links[0].Uri);
        Check("a place", links[1].Destination is { Name: null, PageIndex: 1, Left: null, Top: 50 });
        Check("a named place, looked up", links[2].Destination is { Name: "chapter-3", PageIndex: 1, Left: 20, Top: 100 });
        Check("a name that is not there", links[3].Destination is { Name: "missing", PageIndex: null });
        Check("a link that starts a program, or does nothing", links.Skip(4).All(l => l.Uri is null && l.Destination is null));
    }

    private static void WhatArkkiWrites()
    {
        var doc = new PdfDocument();
        PdfPage page = doc.AddPage();
        page.AddSignatureField("signer", 50, 100, 180, 40);
        PdfAnnotationInfo field = PdfReader.Open(doc.ToArray()).GetAnnotations(0).Single();
        Check("a field's place reads back as it was given", field.Kind == PdfAnnotationKind.Widget && field.Author is null
            && Math.Abs(field.Bounds.X - 50) < 0.01 && Math.Abs(field.Bounds.Y - 100) < 0.01 && Math.Abs(field.Bounds.Width - 180) < 0.01 && Math.Abs(field.Bounds.Height - 40) < 0.01, field.Bounds.ToString());
    }

    private static void Damaged()
    {
        Equal("no list at all", 0, Read(Doc("12")).Count);
        Equal("entries that are no annotations", 1, Read(Doc("[12 null 99 0 R (x) << /Subtype /Text >>]")).Count);
        PdfAnnotationInfo odd = Read(Doc("[<< /Subtype (Text) /Rect [1 2 3] /QuadPoints [1 2 3 4 5 6 7 /x] /C [1 2] /F /x /T 4 /M 5 /Open 6 /IRT 7 >>]"))[0];
        Check("entries of the wrong kind count as missing", odd is { Kind: PdfAnnotationKind.Other, Subtype: "", Color: null, Flags: PdfAnnotationFlags.None, Author: null, ModifiedText: null, IsOpen: null, ReplyTo: null }
            && odd.Bounds == default && odd.Boxes.Count == 1);
        Equal("one that is listed twice is one", 1, Read(Doc("[5 0 R 5 0 R]", "<< /Subtype /Text /IRT 5 0 R >>")).Count);
        Check("and is no reply to itself", Read(Doc("[5 0 R]", "<< /Subtype /Text /IRT 5 0 R >>"))[0].ReplyTo is null);
        var ring = Read(Doc("[5 0 R 6 0 R]", "<< /Subtype /Text /IRT 6 0 R >>", "<< /Subtype /Text /IRT 5 0 R >>"));
        Equal("replies to each other are told as they are", (1, 0), (ring[0].ReplyTo, ring[1].ReplyTo));
        string far = new('9', 400);
        Check("a rectangle beyond all numbers", Read(Doc($"[<< /Subtype /Text /Rect [0 0 {far} {far}] >>]"))[0].Bounds is { } b && double.IsFinite(b.Width));
        Equal("a name written with escapes", PdfAnnotationKind.Link, Read(Doc("[<< /Subtype /L#69nk >>]"))[0].Kind);
        byte[] cut = Reviewed()[..^300];
        bool ends;
        try { Read(cut); ends = true; }
        catch (InvalidDataException) { ends = true; }
        Check("a truncated file ends in an answer or a refusal", ends);
    }

    private static void Oversized()
    {
        // A hundred thousand annotations that share one long text and one long list of quads: the file is small, and
        // so must the memory be.
        string quads = string.Concat(Enumerable.Repeat("0 0 1 0 0 1 1 1 ", 20_000));
        string many = string.Concat(Enumerable.Repeat("<</Subtype/Highlight/Contents 5 0 R/T 5 0 R/QuadPoints 6 0 R>>", 110_000));
        byte[] file = Doc($"[{many}]", $"({new string('x', 1 << 20)})", $"[{quads}]");
        long before = GC.GetAllocatedBytesForCurrentThread();
        var all = Read(file);
        Equal("a list is cut at a hundred thousand", 100_000, all.Count);
        Check("what annotations share is kept once", ReferenceEquals(all[0].Contents, all[^1].Contents) && ReferenceEquals(all[0].Boxes, all[^1].Boxes));
        Check("in memory of the file's own size", GC.GetAllocatedBytesForCurrentThread() - before < 500_000_000);
    }
}
