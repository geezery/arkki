using System.Globalization;
using System.Xml;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Invoicing;

/// <summary>
/// Looks at a hybrid invoice from its three sides: the XML that programs read, what the PDF says the XML is, and the pages that
/// people read. Where they disagree, one receiver books by the first and another pays by the last, so each disagreement is a finding.
/// Whether the invoice itself is right is not asked here; that is <see cref="InvoiceRules"/>.
/// </summary>
internal sealed class HybridCheck
{
    /// <summary>The names under which a hybrid invoice carries its XML.</summary>
    public static readonly string[] Names = ["factur-x.xml", "xrechnung.xml", "zugferd-invoice.xml"];

    private const string PdfAId = "http://www.aiim.org/pdfa/ns/id/";
    /// <summary>What the namespaces of Factur-X and of ZUGFeRD 2 share; the four properties are looked for in any that has it.</summary>
    private const string Hybrid = ":pdfa:CrossIndustryDocument:invoice:";
    private static readonly string[] Properties = ["DocumentType", "DocumentFileName", "Version", "ConformanceLevel"];
    private readonly List<InvoiceIssue> _issues = [];

    public static List<InvoiceIssue> Check(byte[] pdf)
    {
        var check = new HybridCheck();
        PdfReader reader = PdfReader.Open(pdf);
        if (check.Inside(reader.GetAttachments()) is not var (attachment, message)) return check._issues;
        check.Relationship(attachment);
        check.Metadata(reader, attachment, message);
        check.Pages(reader.ExtractText(), message.Invoice);
        return check._issues;
    }

    private void Issue(string rule, string message, bool error = true, string? term = null, string? path = null) => _issues.Add(new(rule, message, error) { Term = term, Path = path });

    /// <summary>The attachment that is the invoice, read; null when there is none that can be read, which is then a finding.</summary>
    private (PdfAttachment, InvoiceMessage)? Inside(IReadOnlyList<PdfAttachment> attachments)
    {
        PdfAttachment? named = Names.Select(name => attachments.FirstOrDefault(a => a.Name.Equals(name, StringComparison.OrdinalIgnoreCase))).FirstOrDefault(a => a is not null);
        if (named is not null)
        {
            if (Read(named, out string? why) is { } message) return (named, message);
            Issue("ARKKI-HYBRID-XML", $"The attachment {named.Name} is not an invoice that can be read: {why}");
            return null;
        }
        // An invoice under a name of its sender's own is one that no receiver finds. A few files are tried, not every one of a thousand.
        foreach (PdfAttachment other in attachments.Where(a => a.Name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) || a.MimeType?.Contains("xml", StringComparison.OrdinalIgnoreCase) == true).Take(8))
            if (Read(other, out _) is { } message)
            {
                Issue("ARKKI-HYBRID-NAME", $"The invoice inside is the attachment '{other.Name}', and a receiver looks for {string.Join(", ", Names)}.");
                return (other, message);
            }
        Issue("ARKKI-HYBRID-XML", "The PDF has no e-invoice inside; it is a picture of an invoice for people to read.");
        return null;
    }

    private static InvoiceMessage? Read(PdfAttachment attachment, out string? why)
    {
        why = null;
        try { return InvoiceXml.ReadMessage(attachment.Data, embedded: true); }
        catch (Exception e) when (e is InvalidDataException or NotSupportedException) { why = e.Message; return null; }
    }

    private void Relationship(PdfAttachment attachment)
    {
        // PDF/A-3 wants every attached file to say what it is to the document, and Factur-X names the three that an invoice may be.
        if (attachment.Relationship is null) Issue("ARKKI-HYBRID-RELATIONSHIP", $"The attachment {attachment.Name} does not say what it is to the document (AFRelationship); for an invoice it is Alternative, Source or Data.");
        else if (attachment.Relationship is PdfAttachmentRelationship.Unspecified or PdfAttachmentRelationship.Supplement)
            Issue("ARKKI-HYBRID-RELATIONSHIP", $"The attachment {attachment.Name} is said to be {attachment.Relationship} to the document; for an invoice it is Alternative, Source or Data.", false);
    }

    private void Metadata(PdfReader reader, PdfAttachment attachment, InvoiceMessage message)
    {
        Dictionary<string, string>? said = null;
        try { said = reader.GetXmpMetadata() is { } packet ? Stated(packet) : null; }
        // Metadata that cannot be read says nothing, which is what the findings below tell.
        catch (Exception e) when (e is XmlException or InvalidDataException or NotSupportedException) { }
        if (said is null)
        {
            Issue("ARKKI-HYBRID-PDFA", "The PDF has no metadata that can be read, so it does not say that it is PDF/A-3, nor what the XML inside it is.");
            return;
        }
        if (said.GetValueOrDefault("part") != "3")
            Issue("ARKKI-HYBRID-PDFA", $"The PDF {(said.TryGetValue("part", out string? part) ? $"says that it is PDF/A-{part}" : "does not say that it is PDF/A")}, and a hybrid invoice is PDF/A-3.");
        if (Properties.Where(p => !said.ContainsKey(p)).ToList() is { Count: > 0 } missing)
            Issue("ARKKI-HYBRID-XMP", $"The metadata of the PDF does not have {string.Join(", ", missing)}, by which a receiver knows what the XML inside is.");
        if (said.TryGetValue("DocumentType", out string? type) && type != "INVOICE") Issue("ARKKI-HYBRID-XMP", $"The metadata of the PDF says that the document is of the type '{type}', and the XML inside is an invoice.");
        if (said.TryGetValue("DocumentFileName", out string? name) && name != attachment.Name)
            Issue("ARKKI-HYBRID-FILENAME", $"The metadata of the PDF says that the XML is the file '{name}', and it is attached as '{attachment.Name}'.");
        if (said.TryGetValue("ConformanceLevel", out string? level) && Level(level) is { } stated && Profile(message.Specification) is { } written && stated != written)
            Issue("ARKKI-HYBRID-PROFILE", $"The metadata of the PDF says that the XML is of the profile {level.Trim()}, and the XML says that it follows {message.Specification}.", term: "BT-24");
    }

    /// <summary>
    /// The part of PDF/A and the four properties of a hybrid invoice, each as an element or as an attribute. The packet is the
    /// file's, so it is read as it comes and never built as a tree, without a document type and to a limited depth.
    /// </summary>
    private static Dictionary<string, string> Stated(byte[] packet)
    {
        var said = new Dictionary<string, string>(StringComparer.Ordinal);
        using var input = new MemoryStream(packet);
        using var xml = XmlReader.Create(input, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 16 << 20 });
        string? open = null;
        var text = new System.Text.StringBuilder();
        static string? Key(string space, string name) => space == PdfAId && name == "part" ? name : space.Contains(Hybrid, StringComparison.Ordinal) && Properties.Contains(name) ? name : null;
        while (xml.Read())
        {
            if (xml.Depth > 64) throw new XmlException("The metadata is nested deeper than any is.");
            switch (xml.NodeType)
            {
                case XmlNodeType.Element:
                    bool empty = xml.IsEmptyElement;
                    string? element = open is null && !empty ? Key(xml.NamespaceURI, xml.LocalName) : null;
                    for (bool more = xml.MoveToFirstAttribute(); more; more = xml.MoveToNextAttribute())
                        if (Key(xml.NamespaceURI, xml.LocalName) is { } attribute) said.TryAdd(attribute, xml.Value.Trim());
                    if (element is not null) { open = element; text.Clear(); }
                    break;
                case XmlNodeType.Text or XmlNodeType.CDATA when open is not null:
                    text.Append(xml.Value);
                    break;
                case XmlNodeType.EndElement when open is not null && Key(xml.NamespaceURI, xml.LocalName) == open:
                    said.TryAdd(open, text.ToString().Trim());
                    open = null;
                    break;
            }
        }
        return said;
    }

    /// <summary>A profile as the metadata names it, without the spaces and the case that senders vary; null for a name that is none of the profiles.</summary>
    private static string? Level(string stated) => string.Concat(stated.Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant() switch
    {
        "MINIMUM" => "MINIMUM", "BASICWL" => "BASICWL", "BASIC" => "BASIC", "EN16931" or "COMFORT" => "EN16931", "EXTENDED" => "EXTENDED", "XRECHNUNG" => "XRECHNUNG", _ => null,
    };

    /// <summary>The profile that an XML says it follows, by the identifiers of Factur-X 1.0 and ZUGFeRD 2; null for any other.</summary>
    private static string? Profile(string? specification) => specification switch
    {
        null => null,
        Specifications.En16931 => "EN16931",
        _ when specification.Contains(":xrechnung_", StringComparison.Ordinal) => "XRECHNUNG",
        _ when !specification.Contains("factur-x.eu:1p0:", StringComparison.Ordinal) && !specification.Contains("zugferd.de:2p", StringComparison.Ordinal) => null,
        _ when specification.EndsWith(":minimum", StringComparison.Ordinal) => "MINIMUM",
        _ when specification.EndsWith(":basicwl", StringComparison.Ordinal) => "BASICWL",
        _ when specification.EndsWith(":basic", StringComparison.Ordinal) => "BASIC",
        _ when specification.EndsWith(":extended", StringComparison.Ordinal) => "EXTENDED",
        _ => null,
    };

    /// <summary>What the XML says and the pages do not show. These are warnings: a page is free to say things in its own way, and a person should look.</summary>
    private void Pages(string text, Invoice invoice)
    {
        string squeezed = string.Concat(text.Where(c => !char.IsWhiteSpace(c)));
        if (squeezed.Length == 0)
        {
            Issue("ARKKI-HYBRID-TEXT", "The pages have no text to compare with the XML; they may be pictures of an invoice.", false);
            return;
        }
        string number = string.Concat(invoice.Number.Where(c => !char.IsWhiteSpace(c)));
        if (number.Length > 0 && !squeezed.Contains(number, StringComparison.Ordinal))
            Issue("ARKKI-HYBRID-NUMBER", $"The XML is the invoice {invoice.Number}, and the pages do not show that number.", false, "BT-1", "Number");
        decimal payable = invoice.Sums.Payable;
        if (!Shows(text, payable))
            Issue("ARKKI-HYBRID-AMOUNT", $"The XML says that {XmlOut.Amount(payable)} {invoice.Currency} is to be paid, and the pages do not show that amount.", false, "BT-115", "Totals.Payable");
        // The account matters where money is asked for. One of those in the XML on the pages is enough: a page may well show only the first.
        List<int> accounts = [.. Enumerable.Range(0, invoice.Accounts.Count).Where(i => Iban.IsValid(invoice.Accounts[i].Number))];
        if (invoice.Type != InvoiceType.CreditNote && payable > 0 && accounts.Count > 0 && !accounts.Any(i => squeezed.Contains(Iban.Compact(invoice.Accounts[i].Number), StringComparison.OrdinalIgnoreCase)))
            Issue("ARKKI-HYBRID-ACCOUNT", $"The XML says to pay to the account {Iban.Grouped(invoice.Accounts[accounts[0]].Number)}, and the pages do not show {(accounts.Count == 1 ? "it" : "it or any other account of the XML")}.", false, "BT-84",
                $"Accounts[{accounts[0].ToString(CultureInfo.InvariantCulture)}].Number");
    }

    /// <summary>
    /// True when a text has an amount, whichever marks group its thousands and set off its cents: 1 234,50 and 1.234,50 and 1,234.50
    /// and 1234.50 are one amount. A whole amount may stand without its cents. The sign is not looked at, for a credit note is
    /// written both ways.
    /// </summary>
    internal static bool Shows(string text, decimal amount)
    {
        string digits = XmlOut.Amount(Math.Abs(amount)), whole = digits[..^3], cents = digits[^2..];
        for (int start = 0; start < text.Length; start++)
        {
            if (text[start] != whole[0] || start > 0 && char.IsAsciiDigit(text[start - 1])) continue;
            int at = start, done = 0;
            while (done < whole.Length && at < text.Length)
                if (text[at] == whole[done]) (at, done) = (at + 1, done + 1);
                // A mark may stand only where three digits are left, or six, and so on.
                else if (done > 0 && (whole.Length - done) % 3 == 0 && text[at] is ' ' or '\u00A0' or '\u202F' or '\u2009' or '.' or ',' or '\'' or '\u2019' && at + 1 < text.Length && text[at + 1] == whole[done]) at++;
                else break;
            if (done < whole.Length) continue;
            bool Digit(int i) => i < text.Length && char.IsAsciiDigit(text[i]);
            if (at + 2 < text.Length && text[at] is '.' or ',' && text[at + 1] == cents[0] && text[at + 2] == cents[1] && !Digit(at + 3)) return true;
            if (cents == "00" && !Digit(at) && !(at < text.Length && text[at] is '.' or ',' && Digit(at + 1))) return true;
        }
        return false;
    }
}
