using System.Text;
using System.Xml.Linq;
using Arkki.Pdf;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Custom XMP properties, with the schema description PDF/A asks for, and the bad arguments.</summary>
internal static class XmpTests
{
    private static readonly XNamespace Rdf = "http://www.w3.org/1999/02/22-rdf-syntax-ns#";
    private static readonly XNamespace Orders = "http://example.com/ns/orders/1.0/";
    private static readonly XNamespace PdfaSchema = "http://www.aiim.org/pdfa/ns/schema#";
    private static readonly XNamespace PdfaProperty = "http://www.aiim.org/pdfa/ns/property#";

    public static void Run(bool validate = false)
    {
        PdfDocument archive = Document(pdfA: true);
        byte[] pdf = archive.ToArray();
        if (validate)
        {
            PdfA3bTests.Validate("Custom XMP properties with their extension schema", pdf);
            return;
        }

        XElement xmp = Packet(pdf)!;
        Equal("XMP: a custom property", "1187 & <more>", xmp.Descendants(Orders + "Number").Single().Value);
        Equal("XMP: properties keep their order", "Number|Status", string.Join("|", xmp.Descendants().Where(e => e.Name.Namespace == Orders).Select(e => e.Name.LocalName)));
        Equal("XMP: a property set again has its last value", "open", xmp.Descendants(Orders + "Status").Single().Value);
        XElement schema = xmp.Descendants(PdfaSchema + "namespaceURI").Single().Parent!;
        Equal("PDF/A: the schema is described", ("Order data", "ord"), (schema.Element(PdfaSchema + "schema")!.Value, schema.Element(PdfaSchema + "prefix")!.Value));
        var described = schema.Descendants(PdfaProperty + "name").Select(n => n.Parent!).ToList();
        Equal("PDF/A: every property is described", "Number:Text:external:The order number|Status:Text:external:Status",
            string.Join("|", described.Select(p => string.Join(":", p.Elements().Select(e => e.Value)))));
        Check("PDF/A: schema and property entries are resources", schema.Attribute(Rdf + "parseType")?.Value == "Resource" && described.All(p => p.Attribute(Rdf + "parseType")?.Value == "Resource"));
        Check("XMP: deterministic", pdf.AsSpan().SequenceEqual(Document(pdfA: true).ToArray()));
        Check("XMP: line feeds alone, on every platform", !RawPacket(pdf).Contains((byte)'\r'));
        Check("XMP: line feeds alone in a plain PDF/A packet", !RawPacket(PlainArchive("One\r\nTwo")).Contains((byte)'\r'));

        // Outside PDF/A the packet has the properties and the document's information, and no PDF/A claims.
        byte[] plainPdf = Document(pdfA: false).ToArray();
        XElement plain = Packet(plainPdf)!;
        Equal("plain: the property is there", "open", plain.Descendants(Orders + "Status").Single().Value);
        Check("plain: no PDF/A identification or schema description", !plain.ToString().Contains("pdfaid") && !plain.ToString().Contains("pdfaExtension"));
        Check("plain: the title is repeated", plain.ToString().Contains("Order 1187"));
        Check("plain: no output intent", !Encoding.Latin1.GetString(plainPdf).Contains("/OutputIntents"));
        External.QpdfClean("custom XMP outside PDF/A", plainPdf);
        string? py = External.PyPdf(plainPdf, "r = pypdf.PdfReader(sys.argv[1])\nprint(r.xmp_metadata.dc_title)\nprint(r.trailer['/Root']['/Metadata'].get_data().decode('utf-8'))");
        if (py is not null) Check("pypdf reads the XMP packet", py.Contains("Order 1187") && py.Contains("<ord:Status>open</ord:Status>"), py);

        // An encrypted document's packet is encrypted with the rest.
        PdfDocument locked = Document(pdfA: false);
        locked.Encryption = new PdfEncryption("avain");
        byte[] lockedPdf = locked.ToArray();
        Check("encrypted: the packet is not readable in the file", !Encoding.Latin1.GetString(lockedPdf).Contains("ord:Status"));
        Equal("encrypted: and decrypts", "open", Packet(lockedPdf, "avain")!.Descendants(Orders + "Status").Single().Value);

        // Nothing is written for a document without properties, or with a schema that has none.
        var empty = new PdfDocument();
        empty.AddPage();
        empty.AddXmpSchema("http://example.com/ns/empty/", "empty");
        Check("no properties, no packet", Packet(empty.ToArray()) is null);

        // A reader hands the packet out as the file has it, and null for a file that has none.
        Check("the reader gives the packet", PdfReader.Open(pdf).GetXmpMetadata() is { } read && read.AsSpan().SequenceEqual(RawPacket(pdf)) && Encoding.UTF8.GetString(read).Contains("<ord:Status>open</ord:Status>"));
        Check("the reader gives the packet of a locked file as it was written", Encoding.UTF8.GetString(PdfReader.Open(lockedPdf, "avain").GetXmpMetadata()!).Contains("<ord:Status>open</ord:Status>"));
        Check("the reader gives no packet where there is none", PdfReader.Open(empty.ToArray()).GetXmpMetadata() is null);

        var doc = new PdfDocument();
        PdfXmpSchema ord = doc.AddXmpSchema("http://example.com/ns/orders/1.0/", "ord");
        Equal("the document lists its schemas", ("ord", 0), (doc.XmpSchemas.Single().Prefix, ord.Properties.Count));
        Throws<ArgumentException>("XMP: an empty namespace", () => doc.AddXmpSchema(" ", "a"));
        Throws<ArgumentException>("XMP: a prefix that is not a name", () => doc.AddXmpSchema("http://example.com/a/", "1 a"));
        Throws<ArgumentException>("XMP: a prefix with a colon", () => doc.AddXmpSchema("http://example.com/a/", "a:b"));
        Throws<ArgumentException>("XMP: a prefix XMP uses", () => doc.AddXmpSchema("http://example.com/a/", "dc"));
        Throws<ArgumentException>("XMP: a namespace Arkki writes", () => doc.AddXmpSchema("http://purl.org/dc/elements/1.1/", "mine"));
        Throws<ArgumentException>("XMP: the same prefix twice", () => doc.AddXmpSchema("http://example.com/other/", "ord"));
        Throws<ArgumentException>("XMP: the same namespace twice", () => doc.AddXmpSchema("http://example.com/ns/orders/1.0/", "other"));
        Throws<ArgumentException>("XMP: a property name that is not a name", () => ord.Set("two words", "x"));
        Throws<ArgumentException>("XMP: an empty property name", () => ord.Set("", "x"));
        Throws<ArgumentNullException>("XMP: a null value", () => ord.Set("Name", null!));
        Throws<ArgumentException>("XMP: a control character in a value", () => ord.Set("Name", "a\u0001b"));
        Equal("XMP: a refused property is not added", 0, ord.Properties.Count);
    }

    private static PdfDocument Document(bool pdfA)
    {
        var doc = new PdfDocument { PdfA3b = pdfA, Info = { Title = "Order 1187", CreationDate = new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero) } };
        doc.AddPage().Canvas.Text(doc.AddFont(TestData.Regular), 12, 72, 72, "Order 1187");
        doc.AddXmpSchema("http://example.com/ns/orders/1.0/", "ord", "Order data")
            .Set("Number", "1187 & <more>", "The order number")
            .Set("Status", "draft")
            .Set("Status", "open");
        return doc;
    }

    /// <summary>A PDF/A document with no custom properties and a title that itself has a Windows line ending.</summary>
    private static byte[] PlainArchive(string title)
    {
        var doc = new PdfDocument { PdfA3b = true, Info = { Title = title, CreationDate = new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero) } };
        doc.AddPage().Canvas.Text(doc.AddFont(TestData.Regular), 12, 72, 72, "Archive");
        return doc.ToArray();
    }

    /// <summary>The bytes of a file's XMP packet as they are stored.</summary>
    internal static byte[] RawPacket(byte[] pdf)
    {
        PdfReader reader = PdfReader.Open(pdf);
        return StreamDecoder.Decode((PdfStream)reader.Resolve(reader.Catalog!.Get("Metadata"))!, reader.Resolve);
    }

    /// <summary>The XMP packet of a file, parsed; null when the catalog has no metadata.</summary>
    internal static XElement? Packet(byte[] pdf, string? password = null)
    {
        PdfReader reader = PdfReader.Open(pdf, password);
        if (reader.Resolve(reader.Catalog?.Get("Metadata")) is not PdfStream stream) return null;
        string text = Encoding.UTF8.GetString(StreamDecoder.Decode(stream, reader.Resolve));
        int start = text.IndexOf("<x:xmpmeta", StringComparison.Ordinal), end = text.IndexOf("<?xpacket end", StringComparison.Ordinal);
        return XElement.Parse(text[start..end]);
    }
}
