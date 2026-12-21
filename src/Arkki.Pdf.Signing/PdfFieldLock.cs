using Arkki.Pdf.Internal;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Signing;

/// <summary>
/// The form fields a signature locks: once it is made, changing one of them breaks what the signer agreed to, and
/// <c>PdfForm.Fill</c> and other programs refuse to. The rest can still be filled and signed. Set it in
/// <see cref="PdfSignatureOptions.FieldLock"/>.
/// <para>A field is given by its full name ("buyer.name"). The name of a group ("buyer") stands for every field in it.</para>
/// </summary>
public sealed class PdfFieldLock
{
    private PdfFieldLock(string action, string[] names) { Action = action; Names = names; }

    /// <summary>
    /// Locks every field, empty signature fields included. When others are to sign after this, use
    /// <see cref="AllExcept"/> with their signature fields.
    /// </summary>
    public static PdfFieldLock All { get; } = new("All", []);

    /// <summary>Locks these fields only.</summary>
    /// <exception cref="ArgumentException">No name is given, or one is empty.</exception>
    public static PdfFieldLock Only(params string[] fieldNames) => new("Include", Check(fieldNames));

    /// <summary>Locks every field but these.</summary>
    /// <exception cref="ArgumentException">No name is given, or one is empty.</exception>
    public static PdfFieldLock AllExcept(params string[] fieldNames) => new("Exclude", Check(fieldNames));

    internal string Action { get; }
    internal string[] Names { get; }

    private static string[] Check(string[] names)
    {
        ArgumentNullException.ThrowIfNull(names);
        if (names.Length == 0) throw new ArgumentException("Name at least one field.", nameof(names));
        if (names.Any(string.IsNullOrEmpty)) throw new ArgumentException("A field name is empty.", nameof(names));
        return [.. names.Distinct()];
    }

    /// <summary>Refuses a name no field or group has: a misspelt lock would leave its field open without a word.</summary>
    internal void Validate(IReadOnlyList<PdfFormField> fields, string signatureField)
    {
        foreach (string name in Names)
            if (name != signatureField && !fields.Any(f => f.Name == name || f.Name.StartsWith(name + ".", StringComparison.Ordinal)))
                throw new ArgumentException($"The lock names the field '{name}', which the document does not have.");
    }

    /// <summary>/Action and /Fields, which the field's /Lock and the signature's own parameters share.</summary>
    internal string Entries()
    {
        var b = new ByteBuf(64);
        b.Ascii("/Action /").Ascii(Action);
        if (Names.Length == 0) return System.Text.Encoding.Latin1.GetString(b.Span);
        b.Ascii(" /Fields [");
        for (int i = 0; i < Names.Length; i++)
        {
            if (i > 0) b.Sp();
            PdfSerializer.WriteString(b, PdfSerializer.TextBytes(Names[i]), hex: false);
        }
        return System.Text.Encoding.Latin1.GetString(b.Ascii("]").Span);
    }

    /// <summary>True when a signature field's /Lock, which its maker gave it, says the same as this.</summary>
    internal bool Matches(PdfReader reader, PdfDict fieldLock)
    {
        var names = new HashSet<string>();
        if (reader.Resolve(fieldLock.Get("Fields")) is PdfArray fields)
            foreach (PdfValue v in fields.Items) if (reader.Resolve(v) is PdfString s) names.Add(PdfSerializer.DecodeText(s.Bytes));
        return reader.Resolve(fieldLock.Get("Action")) is PdfName action && action.Encoded == Action && (Action == "All" || names.SetEquals(Names));
    }
}
