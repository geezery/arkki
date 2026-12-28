using System.Globalization;
using System.Text;
using System.Xml.Linq;
using Arkki.Pdf;
using Arkki.Pdf.Reading;
using Arkki.Samples.FacturX;
using Arkki.Samples.Finvoice;

namespace Arkki.Samples.Showcase;

/// <summary>Everything a PDF from somewhere else says about itself, as text: what an inbox or an archive looks at before it takes a file in.</summary>
public static class ReadingExample
{
    /// <summary>
    /// Opens a file nobody has vouched for: with limits that suit the documents expected, and an answer instead of an
    /// exception when it is locked, damaged or made to exhaust the reader.
    /// </summary>
    public static string Examine(byte[] pdf, string? password = null)
    {
        var limits = new PdfReaderOptions
        {
            Password = password, MaxPages = 500, MaxObjects = 200_000, MaxNestingDepth = 100,
            MaxCharactersPerPage = 200_000, MaxDecodedStreamBytes = 32 << 20, MaxTotalDecodedBytes = 256L << 20,
        };
        try { return Describe(PdfReader.Open(pdf, limits)); }
        catch (PdfPasswordException) { return "The file is locked, and this password does not open it."; }
        catch (InvalidDataException e) { return $"The file cannot be read: {e.Message}"; }
    }

    public static string Describe(PdfReader reader)
    {
        var o = new StringBuilder();
        Line(o, $"PDF {reader.Version}, {reader.PageCount} pages, language {reader.Language ?? "not said"}, {(reader.IsEncrypted ? $"encrypted, allowed: {reader.Permissions}" : "not encrypted")}");
        Line(o, $"\"{reader.Info.Title}\" by {reader.Info.Author}, made with {reader.Info.Creator}, {reader.Info.Producer}, changed {reader.Info.ModificationDate?.ToString("u", CultureInfo.InvariantCulture) ?? "never"}");
        // The XMP packet is where a file claims its standards; a program that wants one of them looks for its mark there.
        byte[] xmp = reader.GetXmpMetadata() ?? [];
        Line(o, $"XMP metadata of {xmp.Length} bytes{(Encoding.UTF8.GetString(xmp).Contains("pdfaid:part", StringComparison.Ordinal) ? ", which claims PDF/A" : "")}");
        for (int i = 0; i < reader.PageCount; i++) Page(o, reader, i);
        foreach (PdfBookmarkInfo b in reader.GetBookmarks()) Bookmark(o, b, 0);
        foreach (PdfDestination d in reader.GetNamedDestinations()) Line(o, $"destination {d.Name}: page {d.PageIndex + 1}, {d.Left} from the left, {d.Top} from the top");
        foreach (PdfAttachment a in reader.GetAttachments()) Line(o, $"attachment {a.Name} ({a.MimeType}, {a.Data.Length} bytes): {a.Description}");
        foreach (PdfFormField f in reader.GetFormFields()) Field(o, f);
        Active(o, reader.GetActiveContent());
        Unread(o, reader.GetReadReport());
        return o.ToString();
    }

    /// <summary>
    /// Takes the invoice out of a PDF as data: a Finvoice message, or the EN 16931 XML of a Factur-X file. The attachment
    /// is found by its name, which each standard fixes, and read as any XML from outside.
    /// </summary>
    public static string ReadInvoice(byte[] pdf)
    {
        PdfAttachment? message = PdfReader.Open(pdf).GetAttachments().FirstOrDefault(a => a.Name is FinnishInvoice.MessageName or HybridInvoice.FileName);
        if (message is null) return "There is no invoice inside.\n";
        if (message.Name == FinnishInvoice.MessageName)
        {
            using var input = new MemoryStream(message.Data);
            FinvoiceInvoice invoice = FinvoiceReader.Load(input);
            return string.Create(CultureInfo.InvariantCulture, $"Finvoice {invoice.InvoiceNumber}: {invoice.Seller.Name} to {invoice.Buyer.Name}, {invoice.Rows.Count} rows, {invoice.TotalVatIncluded} {invoice.Currency}, due {invoice.DueDate:yyyy-MM-dd}, reference {invoice.EpiReference}\n");
        }
        using var xml = System.Xml.XmlReader.Create(new MemoryStream(message.Data), new System.Xml.XmlReaderSettings { DtdProcessing = System.Xml.DtdProcessing.Prohibit });
        XElement root = XElement.Load(xml);
        string Value(string element) => root.Descendants().First(e => e.Name.LocalName == element).Value.Trim();
        return $"Factur-X {root.Descendants().First(e => e.Name.LocalName == "ExchangedDocument").Elements().First().Value}: {Value("SellerTradeParty")[..20]}..., {Value("GrandTotalAmount")} {Value("InvoiceCurrencyCode")}, reference {Value("PaymentReference")}\n";
    }

    /// <summary>Finds a text and gives the places to mark: one box for each line the match runs over.</summary>
    public static string Find(byte[] pdf, string text)
    {
        PdfReader reader = PdfReader.Open(pdf);
        var o = new StringBuilder();
        foreach (PdfTextMatch match in reader.SearchText(text, new PdfTextSearchOptions { IgnoreCase = true, WholeWords = true, IgnoreCharacterForms = true }))
        {
            PdfBox first = match.Boxes[0];
            Line(o, $"page {match.PageIndex + 1}: \"{match.Text}\" at {first.X:0.#}, {first.Y:0.#} to {first.Right:0.#}, {first.Bottom:0.#}");
            // The rest of the line right of the match: how a number is read from beside its label.
            var rest = new PdfBox(first.Right, first.Y, reader.GetPageSize(match.PageIndex).Width - first.Right, first.Height);
            Line(o, $"  beside it: {reader.ExtractText(match.PageIndex, rest).Trim()}");
        }
        // A label known letter by letter needs no options.
        Line(o, $"runs that hold it on the first page: {reader.FindText(0, text, ignoreCase: true).Count}");
        return o.ToString();
    }

    private static void Page(StringBuilder o, PdfReader reader, int index)
    {
        (double width, double height) = reader.GetPageSize(index);
        PdfPageBoxes boxes = reader.GetPageBoxes(index);
        string label = reader.GetPageLabels()?[index] ?? $"{index + 1}";
        Line(o, $"page {label}: {width:0} x {height:0} pt, turned {boxes.Rotation}, sheet {Size(boxes.MediaBox)}, shown {Size(boxes.CropBox)}, bleed {Size(boxes.BleedBox)}, trimmed {Size(boxes.TrimBox)}, art {Size(boxes.ArtBox)}");
        if (reader.GetPageRotation(index) != 0 || boxes.CropBox != boxes.MediaBox) Line(o, $"  the trimmed part starts at {boxes.ToCanvas(boxes.TrimBox).X:0}, {boxes.ToCanvas(boxes.TrimBox).Y:0} as shown");
        PdfTextRun? largest = reader.ExtractTextRuns(index).MaxBy(r => r.FontSize);
        if (largest is not null) Line(o, $"  largest text: \"{largest.Text}\", {largest.FontSize:0.#} pt at {largest.X:0}, {largest.Y:0}, {largest.Width:0} x {largest.Height:0}");
        foreach (PdfTextLine line in reader.GetTextLines(index).Take(3)) Line(o, $"  {line.Box.Y:0}: {line.Text} ({line.Runs.Count} runs)");
        foreach (PdfAnnotationInfo a in reader.GetAnnotations(index))
        {
            string where = a.Destination is { PageIndex: { } page } ? $"to page {page + 1}" : a.Uri ?? a.Contents ?? "";
            Line(o, $"  {a.Kind} ({a.Subtype}) in {a.Boxes.Count} parts at {a.Bounds.X:0}, {a.Bounds.Y:0}: {where}");
            // Comments of a review: who, when, about what, and which one they answer.
            if (a.Author is not null) Line(o, $"    {a.Author}, {a.Modified?.ToString("u", CultureInfo.InvariantCulture) ?? a.ModifiedText}, {a.Subject}, colour {a.Color}, {a.Flags}, open {a.IsOpen}, answers {a.ReplyTo}");
        }
    }

    private static void Bookmark(StringBuilder o, PdfBookmarkInfo b, int depth)
    {
        Line(o, $"{new string(' ', depth * 2)}bookmark {b.Title}: page {b.PageIndex + 1}, {b.Top:0} from the top{(b.IsOpen ? "" : ", closed")}");
        foreach (PdfBookmarkInfo child in b.Children) Bookmark(o, child, depth + 1);
    }

    private static void Field(StringBuilder o, PdfFormField f)
    {
        string kind = f switch
        {
            { IsComboBox: true, IsEditable: true } => "drop-down list, or a text of your own",
            { IsComboBox: true } => "drop-down list",
            { IsMultiSelect: true } => "list of several choices",
            _ => f.Kind.ToString(),
        };
        string value = f.Kind == PdfFieldKind.CheckBox ? f.IsChecked ? "ticked" : "not ticked" : f.Values.Count > 1 ? string.Join(" + ", f.Values) : f.Value ?? "empty";
        Line(o, $"field {f.Name}: {kind}{(f.ReadOnly ? ", locked" : "")}{(f.Options.Count > 0 ? $", one of {f.Options.Count}" : "")}: {value}");
    }

    private static void Active(StringBuilder o, PdfActiveContent active)
    {
        // What a file can do on its own is told, never run. A mail gateway stops here.
        bool risky = active.HasJavaScript || active.HasLaunchActions || active.RunsOnOpen || active.Has(PdfActiveContentKind.SubmitForm);
        Line(o, $"active content: {(risky ? "stop and look" : "nothing that runs")}; links out {active.HasExternalLinks}, files inside {active.HasEmbeddedFiles}, all of it seen {active.IsComplete}");
        foreach (PdfActiveContentItem i in active.Items.Take(20))
            Line(o, $"  {i.Kind} ({i.Type}) in {i.Place} {i.Name}, page {i.PageIndex + 1}, object {i.ObjectNumber}, on {i.Trigger}, at once {i.RunsOnOpen}: {i.Detail}");
    }

    /// <summary>What of the text could not be read: such a file is for a person to look at, not for a program to file.</summary>
    private static void Unread(StringBuilder o, PdfReadReport report)
    {
        Line(o, $"text: {(report.IsComplete ? "all of it read" : report.IsTextComplete ? "all of it read, but not every picture" : "not all of it read")}");
        foreach (PdfReadIssue i in report.Issues)
            Line(o, $"  page {i.PageIndex + 1}: {i.Count} {i.Kind switch { PdfReadIssueKind.UnknownCharacters => $"characters of {i.FontName} are not known", PdfReadIssueKind.UnreadableImage => $"pictures not read: {i.Detail}", _ => $"parts left out: {i.Detail}" }}");
    }

    /// <summary>
    /// What a program can find wrong with the tags of a file, the structure a screen reader reads it by: for a file about to
    /// be published, and for one that arrives. What is found comes with its page and the way to the element, and with what
    /// to do about it.
    /// </summary>
    public static string Tags(byte[] pdf)
    {
        PdfTagReport report = PdfReader.Open(pdf).GetTagReport();
        var o = new StringBuilder();
        Line(o, $"{(report.IsTagged ? "tagged" : "not tagged")}, {(report.PdfUAPart is { } part ? $"says it follows PDF/UA-{part}" : "claims no standard")}, {(report.IsClean ? "nothing found" : $"{report.Issues.Count} findings")}{(report.IsComplete ? "" : ", and not all of it could be looked at")}");
        foreach (PdfTagIssue i in report.Issues)
            Line(o, $"  {(i.PageIndex is { } page ? $"page {page + 1}: " : "")}{i.Kind}{(i.Count > 1 ? $" x {i.Count}" : "")}{(i.Element is null ? "" : $" at {i.Element}")}{(i.Detail is null ? "" : $" ({i.Detail})")}: {Remedy(i.Kind)}");
        return o.ToString();
    }

    private static string Remedy(PdfTagIssueKind kind) => kind switch
    {
        PdfTagIssueKind.NotTagged => "make the document again with tags; they cannot be added to a file afterwards",
        PdfTagIssueKind.ContentNotTagged => "draw it inside a tag, or as an artifact when it is decoration",
        PdfTagIssueKind.FigureWithoutDescription => "say in words what the picture shows",
        PdfTagIssueKind.NoTitle or PdfTagIssueKind.TitleNotShown or PdfTagIssueKind.NoLanguage => "set the title and the language of the document",
        PdfTagIssueKind.Suspect => "a part of the file came from one without tags: read it through with a screen reader",
        PdfTagIssueKind.AnnotationNotTagged or PdfTagIssueKind.AnnotationWithoutDescription or PdfTagIssueKind.TabOrderNotByStructure => "make the links and fields in a tagged document, with descriptions",
        _ => "have the program that made the file put it right",
    };

    private static string Size(PdfRectangle r) => string.Create(CultureInfo.InvariantCulture, $"{r.Width:0} x {r.Height:0}");

    internal static void Line(StringBuilder o, FormattableString text) => o.Append(text.ToString(CultureInfo.InvariantCulture)).Append('\n');
}
