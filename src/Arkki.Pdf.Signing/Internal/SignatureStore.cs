using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Arkki.Pdf.Internal;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Signing.Internal;

/// <summary>Finds the signatures of a document: every signature field with a value, by its full name.</summary>
internal static class SignatureFields
{
    public static List<(string Name, PdfDict Field, PdfDict Signature)> Find(PdfReader reader)
    {
        var found = new List<(string, PdfDict, PdfDict)>();
        long work = 0;
        if (reader.Resolve(reader.AcroForm?.Get("Fields")) is PdfArray fields)
            Collect(reader, fields, "", null, new HashSet<int>(), ref work, 0, found);
        return found;
    }

    private static void Collect(PdfReader reader, PdfArray kids, string prefix, string? inheritedType, HashSet<int> seen, ref long work, int depth,
        List<(string, PdfDict, PdfDict)> found)
    {
        if (depth > 32) return;
        foreach (PdfValue item in kids.Items)
        {
            if (item is PdfRef r && !seen.Add(r.Number)) continue;
            if (reader.Resolve(item) is not PdfDict field) continue;
            string? partial = reader.Resolve(field.Get("T")) is PdfString t ? PdfSerializer.DecodeText(t.Bytes) : null;
            // A list of children may be its own grandchild, and a name of a million characters be taken over by thousands.
            work += partial is null ? 1 : 1 + prefix.Length + partial.Length;
            if (work > ReaderLimits.FieldWork) throw new InvalidDataException("The form's fields share too much between them.");
            string name = partial is null ? prefix : prefix.Length == 0 ? partial : prefix + "." + partial;
            string? type = reader.Resolve(field.Get("FT")) is PdfName ft ? ft.Encoded : inheritedType;
            if (type == "Sig" && reader.Resolve(field.Get("V")) is PdfDict sig) found.Add((name, field, sig));
            if (reader.Resolve(field.Get("Kids")) is PdfArray children) Collect(reader, children, name, type, seen, ref work, depth + 1, found);
        }
    }

    /// <summary>True for a document timestamp: a signature whose value is an RFC 3161 token over the file.</summary>
    public static bool IsDocumentTimestamp(PdfReader reader, PdfDict signature) =>
        reader.Resolve(signature.Get("SubFilter")) is PdfName { Encoded: "ETSI.RFC3161" }
        || reader.Resolve(signature.Get("Type")) is PdfName { Encoded: "DocTimeStamp" };
}

/// <summary>
/// The document security store (DSS, PAdES part 4): the certificates, revocation lists and OCSP responses a file
/// carries so its signatures can be validated long after the authorities' own servers are gone.
/// </summary>
internal sealed class Dss
{
    private const int MaxItems = 2000;

    /// <summary>Why a check may lack what the store holds, once the store has gone over the limit.</summary>
    public const string CutProblem = "The file's document security store lists more than 2000 certificates, revocation lists or OCSP responses of one kind; only the first 2000 were read.";

    /// <summary>True when a list of the store held more than is read, so what is after the limit was left out.</summary>
    public bool IsCut { get; private set; }

    public List<X509Certificate2> Certificates { get; } = [];
    public List<(byte[] Data, long Offset)> Crls { get; } = [];
    public List<(byte[] Data, long Offset)> Ocsps { get; } = [];

    /// <summary>The references the store already lists, kept when it is extended.</summary>
    public List<PdfValue> CertificateRefs { get; } = [];
    public List<PdfValue> CrlRefs { get; } = [];
    public List<PdfValue> OcspRefs { get; } = [];

    public static Dss Read(PdfReader reader)
    {
        var dss = new Dss();
        if (reader.Resolve(reader.Catalog?.Get("DSS")) is not PdfDict dict) return dss;
        foreach (var (data, _) in dss.Streams(reader, dict, "Certs", dss.CertificateRefs))
        {
            try { dss.Certificates.Add(X509CertificateLoader.LoadCertificate(data)); }
            catch (CryptographicException) { }
        }
        dss.Crls.AddRange(dss.Streams(reader, dict, "CRLs", dss.CrlRefs));
        dss.Ocsps.AddRange(dss.Streams(reader, dict, "OCSPs", dss.OcspRefs));
        return dss;
    }

    /// <summary>The streams a list of the store names, and where in the file each one is.</summary>
    private IEnumerable<(byte[] Data, long Offset)> Streams(PdfReader reader, PdfDict dss, string key, List<PdfValue> refs)
    {
        if (reader.Resolve(dss.Get(key)) is not PdfArray array) yield break;
        IsCut |= array.Items.Count > MaxItems;
        var seen = new HashSet<int>();
        foreach (PdfValue item in array.Items.Take(MaxItems))
        {
            if (item is PdfRef named && !seen.Add(named.Number)) continue;
            refs.Add(item);
            if (reader.Resolve(item) is not PdfStream stream) continue;
            byte[]? data = null;
            try { data = reader.Decode(stream); }
            catch (Exception e) when (e is InvalidDataException or NotSupportedException && !ReaderLimit.IsLimit(e)) { }
            if (data is not null) yield return (data, item is PdfRef r ? reader.EntryOf(r.Number).Offset : 0);
        }
    }

    /// <summary>The store's lists and responses, or only those in the first <paramref name="end"/> bytes of the file.</summary>
    public RevocationData ToRevocationData(long end = long.MaxValue)
    {
        var data = new RevocationData();
        foreach (var (crl, offset) in Crls) if (offset < end) data.AddCrl(crl);
        foreach (var (ocsp, offset) in Ocsps) if (offset < end) data.AddOcsp(ocsp);
        return data;
    }
}
