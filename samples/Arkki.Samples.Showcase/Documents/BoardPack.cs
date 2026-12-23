using Arkki.Pdf;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;

namespace Arkki.Samples.Showcase;

/// <summary>
/// One file for a meeting, put together from finished PDFs: chosen pages of each are taken along and stamped with their item and
/// page, a sideways page is turned, and a contents page with thumbnails links to every item. The sources go along as attachments.
/// </summary>
internal static class BoardPack
{
    private static readonly Color Ink = Color.FromHex("#141B2D"), Red = Color.FromHex("#C1121F"), Pale = Color.FromHex("#F4F5F8"), Muted = Color.FromHex("#6A7285");

    private sealed record Item(string Number, string Title, string Owner, string File, byte[] Pdf, int[] Pages);

    public static byte[] Build()
    {
        Item[] items =
        [
            new("1", "Annual report 2026: results and accounts", "Chief financial officer", "annual-report.pdf", AnnualReport.Build(), [0, 1, 2]),
            new("2", "Investment portfolio at the turn of the year", "Treasurer", "portfolio.pdf", PortfolioReport.Build(), [0]),
            new("3", "Supply agreement 2027-014, for approval", "Legal counsel", "agreement.pdf", Agreement.Build(), [0, 1]),
            new("4", "Flange DN 80: drawing for item 3", "Chief engineer", "flange.pdf", Datasheet.Build(), [0]),
        ];
        // Merge joins whole files; ExtractPages takes along only what the board needs to read.
        PdfDocument doc = PdfDocument.Merge(items.Select(i => PdfDocument.ExtractPages(i.Pdf, i.Pages).ToArray()));
        (doc.Info.Title, doc.Info.Author, doc.Info.CreationDate, doc.Language, doc.CompressObjects) = ("Board meeting 2/2027, papers", "Office of the board", Typeset.Today, "en", true);
        var type = new Typeset(doc);

        // The drawing is a landscape sheet: turned, it prints like the portrait pages around it.
        PdfPage drawing = doc.Pages[^1];
        drawing.Rotation = 90;

        // Two pages that were not in any file.
        PdfPage cover = doc.InsertPage(0, PageSize.A4), contents = doc.InsertPage(1, PageSize.A4);
        var starts = new PdfPage[items.Length];
        for (int i = 0, page = 2; i < items.Length; page += items[i++].Pages.Length)
        {
            starts[i] = doc.Pages[page];
            for (int p = 0; p < items[i].Pages.Length; p++) Stamp(doc.Pages[page + p], type, items[i].Number, p + 1, items[i].Pages.Length, page + p + 1);
        }
        Cover(cover, type);
        Contents(contents, type, items, starts);

        PdfBookmark all = doc.Outline.Add("Papers", contents);
        for (int i = 0; i < items.Length; i++) all.Add($"{items[i].Number}  {items[i].Title}", starts[i]);
        doc.Outline.Add("Cover", cover);
        foreach (Item item in items) doc.Attach(item.File, item.Pdf, "application/pdf", item.Title);
        return doc.ToArray();
    }

    private static void Cover(PdfPage page, Typeset type)
    {
        PdfCanvas c = page.Canvas;
        c.SetFillColor(Ink);
        c.FillRect(0, 0, page.Width, page.Height);
        c.Save();
        c.SetOpacity(0.08);
        for (int i = 0; i < 9; i++) Shapes.Ring(c, page.Width, page.Height, 520 - i * 56, 494 - i * 56, 0.75, 1, Color.White);
        c.Restore();
        c.SetFillColor(Red);
        c.FillRect(56, 226, 64, 6);
        new Column(
            new TextBlock("Board meeting\n2/2027", new TextStyle(type.Display, 56, Ink: Color.White, LineHeight: 1.08)),
            new TextBlock("Thursday 11 March 2027, 9:00\nHead office, meeting room Saimaa", new TextStyle(type.Sans, 14, Ink: Pale, LineHeight: 1.5)) { SpaceBefore = 20 },
            new TextBlock("Confidential. Copy 7 of 9.", new TextStyle(type.Sans, 10, Bold: true, Ink: Color.FromHex("#FF8A8F"))) { SpaceBefore = 250 }).DrawOn(c, 56, 256, 460);
    }

    private static void Contents(PdfPage page, Typeset type, Item[] items, PdfPage[] starts)
    {
        PdfCanvas c = page.Canvas;
        new TextBlock("Papers", new TextStyle(type.Display, 34, Ink: Ink)).DrawOn(c, 56, 56, 400);
        for (int i = 0, first = 3; i < items.Length; first += items[i++].Pages.Length)
        {
            double y = 122 + i * 162;
            c.SetFillColor(Pale);
            c.FillRoundedRect(56, y, page.Width - 112, 146, 6);
            // The page itself, small: a graphic keeps text and lines as they are.
            PdfGraphic thumbnail = PdfGraphic.Load(items[i].Pdf, items[i].Pages[0]);
            double scale = Math.Min(92 / thumbnail.Width, 122 / thumbnail.Height), w = thumbnail.Width * scale, h = thumbnail.Height * scale;
            double x = 68 + (92 - w) / 2, top = y + (146 - h) / 2;
            c.SetFillColor(Color.White);
            c.FillRect(x, top, w, h);
            c.Graphic(thumbnail, x, top, w, h);
            c.SetStrokeColor(Muted);
            c.SetLineWidth(0.4);
            c.StrokeRect(x, top, w, h);
            new Column(
                new TextBlock($"Item {items[i].Number}", new TextStyle(type.Sans, 9, Bold: true, Ink: Red)),
                new TextBlock(items[i].Title, new TextStyle(type.Sans, 14, Bold: true, Ink: Ink)) { SpaceBefore = 3 },
                new TextBlock($"{items[i].Owner}\nPage {first}, {items[i].Pages.Length} {(items[i].Pages.Length == 1 ? "page" : "pages")}. The whole file is attached as {items[i].File}.", new TextStyle(type.Sans, 9, Ink: Muted, LineHeight: 1.5)) { SpaceBefore = 6 })
                .DrawOn(c, 184, y + 22, page.Width - 184 - 72);
            page.AddLink(56, y, page.Width - 112, 146, starts[i]);
        }
    }

    /// <summary>Drawn over the page as it came: a tab at the edge and the number of the page in the whole pack.</summary>
    private static void Stamp(PdfPage page, Typeset type, string item, int number, int count, int inPack)
    {
        PdfCanvas c = page.Canvas;
        c.SetFillColor(Red);
        c.FillRect(page.Width - 16, 90 + 46 * (int.Parse(item, System.Globalization.CultureInfo.InvariantCulture) - 1), 16, 40);
        c.SetFillColor(Color.White);
        c.TextCentered(type.Sans.Bold, 10, page.Width - 8, 114 + 46 * (int.Parse(item, System.Globalization.CultureInfo.InvariantCulture) - 1), item);
        string text = $"Board 2/2027  \u00B7  item {item}, {number}/{count}  \u00B7  p. {inPack}";
        double wide = type.Sans.Regular.Width(text, 7);
        c.SetFillColor(Color.White);
        c.FillRect(page.Width - wide - 34, page.Height - 17, wide + 12, 12);
        c.SetFillColor(Red);
        c.TextRight(type.Sans.Regular, 7, page.Width - 28, page.Height - 8.5, text);
    }
}
