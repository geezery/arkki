using Arkki.Pdf;
using Arkki.Pdf.Layout;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Drawing and its tag in one call: the same file as with the calls apart, and never a tag left open.</summary>
internal static class CanvasTagTests
{
    public static void Run()
    {
        byte[] apart = Draw((c, f) =>
        {
            c.BeginTag(PdfTag.H1); c.Text(f, 10, 10, 20, "Title"); c.EndTag();
            c.BeginTag(PdfTag.P); c.TextRight(f, 10, 190, 20, "right"); c.EndTag();
            c.BeginTag(PdfTag.P); c.TextCentered(f, 10, 100, 40, "centre"); c.EndTag();
            c.BeginTag(PdfTag.Table);
            c.BeginTag(PdfTag.TR);
            c.BeginTag(PdfTag.TD); c.Text(f, 10, 10, 60, "cell"); c.EndTag();
            c.EndTag();
            c.EndTag();
            c.BeginTag(PdfTag.Figure, "A square"); c.FillRect(10, 80, 20, 20);
            c.BeginArtifact(); c.Line(0, 80, 200, 80); c.EndArtifact();
            c.EndTag();
        });
        Action<PdfCanvas, PdfFont> together = (c, f) =>
        {
            c.Text(f, 10, 10, 20, "Title", PdfTag.H1);
            c.TextRight(f, 10, 190, 20, "right", PdfTag.P);
            c.TextCentered(f, 10, 100, 40, "centre", PdfTag.P);
            c.Tag(PdfTag.Table, () => c.Tag(PdfTag.TR, () => c.Text(f, 10, 10, 60, "cell", PdfTag.TD)));
            c.Tag(PdfTag.Figure, "A square", () =>
            {
                c.FillRect(10, 80, 20, 20);
                c.Artifact(() => c.Line(0, 80, 200, 80));
            });
        };
        Check("one call writes the bytes of the calls apart", apart.AsSpan().SequenceEqual(Draw(together)));
        byte[] plain = Draw((c, f) =>
        {
            c.Text(f, 10, 10, 20, "Title");
            c.TextRight(f, 10, 190, 20, "right");
            c.TextCentered(f, 10, 100, 40, "centre");
            c.Text(f, 10, 10, 60, "cell");
            c.FillRect(10, 80, 20, 20);
            c.Line(0, 80, 200, 80);
        }, tagged: false);
        Check("in a document that is not tagged they only draw", plain.AsSpan().SequenceEqual(Draw(together, tagged: false)));

        Mistakes();
    }

    private static void Mistakes()
    {
        PdfDocument doc = TaggedPdfTests.New(out TextStyle style);
        PdfFont f = style.Font;
        PdfCanvas c = doc.AddPage(200, 200).Canvas;
        Throws<InvalidOperationException>("a tag left open in the drawing is refused", () => c.Tag(PdfTag.Sect, () => c.BeginTag(PdfTag.P)));
        Throws<InvalidOperationException>("an artifact scope left open too", () => c.Artifact(c.BeginArtifact));
        Throws<InvalidOperationException>("the drawing cannot end the tag around it", () => c.Tag(PdfTag.P, c.EndTag));
        Throws<InvalidOperationException>("nor the artifact scope", () => c.Artifact(c.EndArtifact));
        Throws<InvalidOperationException>("a cell outside a row is refused", () => c.Text(f, 10, 10, 10, "x", PdfTag.TD));
        Throws<InvalidOperationException>("text straight into a group is refused", () => c.Text(f, 10, 10, 10, "x", PdfTag.Table));
        Throws<TimeoutException>("what the drawing throws comes out as it is", () => c.Tag(PdfTag.Sect, () => c.Artifact(() => { c.BeginArtifact(); throw new TimeoutException(); })));
        Throws<ArgumentException>("an empty description is refused", () => c.Tag(PdfTag.Figure, " ", () => { }));
        Throws<ArgumentNullException>("a drawing is needed", () => c.Tag(PdfTag.P, null!));
        Throws<ArgumentNullException>("and for an artifact", () => c.Artifact(null!));
        Throws<ArgumentOutOfRangeException>("a tag that does not exist is refused", () => c.Tag((PdfTag)99, () => { }));
        Equal("nothing is left open after a mistake", 0, c.OpenScopes);
        c.Text(f, 10, 10, 20, "still a paragraph", PdfTag.P);
        Check("and what is drawn next is read", c.TakesTags && TaggedPdfTests.Read("after mistakes", doc).Text.Contains("still a paragraph"));
    }

    private static byte[] Draw(Action<PdfCanvas, PdfFont> draw, bool tagged = true)
    {
        PdfDocument doc = TaggedPdfTests.New(out TextStyle style);
        doc.Tagged = tagged;
        draw(doc.AddPage(200, 200).Canvas, style.Font);
        return doc.ToArray();
    }
}
