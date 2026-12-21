using System.Text;

namespace Arkki.Pdf.Reading;

// The object model of a parsed PDF file. Values keep their source spelling where it matters
// (numbers, names), so an imported object is written back byte-for-byte equivalent.

internal abstract class PdfValue;

internal sealed class PdfNull : PdfValue
{
    public static readonly PdfNull Instance = new();
}

internal sealed class PdfBool(bool value) : PdfValue
{
    public static readonly PdfBool True = new(true), False = new(false);
    public bool Value { get; } = value;
}

/// <summary>A number, kept as written in the file.</summary>
internal sealed class PdfNumber(string text) : PdfValue
{
    public string Text { get; } = text;
    public double Value => double.TryParse(Text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double v) ? v : 0;
    public int IntValue => (int)Math.Round(Value);
    public long LongValue => (long)Math.Round(Value);
}

/// <summary>A name, kept in its encoded form without the leading slash (#xx escapes included).</summary>
internal sealed class PdfName(string encoded) : PdfValue
{
    public string Encoded { get; } = encoded;

    /// <summary>The name with its #xx escapes decoded: /Doc#4DDP is DocMDP. Compare with this where a file could hide a meaning.</summary>
    public string Decoded => field ??= AttachmentReader.DecodeName(Encoded); // once: thousands of places can refer to a long one
}

internal sealed class PdfString(byte[] bytes, bool hex) : PdfValue
{
    public byte[] Bytes { get; } = bytes;
    public bool Hex { get; } = hex;
}

internal sealed class PdfRef(int number, int generation) : PdfValue
{
    public int Number { get; } = number;
    public int Generation { get; } = generation;
}

internal sealed class PdfArray(List<PdfValue> items) : PdfValue
{
    public List<PdfValue> Items { get; } = items;
}

internal class PdfDict(List<KeyValuePair<string, PdfValue>> entries) : PdfValue
{
    /// <summary>Entries in file order; keys are encoded names without the slash.</summary>
    public List<KeyValuePair<string, PdfValue>> Entries { get; } = entries;

    /// <summary>From this many keys on, a dictionary is looked up through an index: a page can ask for a font a million times.</summary>
    public const int ManyKeys = 64;

    private Dictionary<string, PdfValue>? _index;

    public PdfValue? Get(string key)
    {
        if (Entries.Count > ManyKeys)
        {
            if (_index is null)
            {
                var index = new Dictionary<string, PdfValue>(Entries.Count);
                foreach (var e in Entries) index.TryAdd(e.Key, e.Value);
                _index = index;
            }
            return _index.GetValueOrDefault(key);
        }
        foreach (var e in Entries) if (e.Key == key) return e.Value;
        return null;
    }

    /// <summary>
    /// The entry whose key means <paramref name="key"/> also when it is written with escapes: /J#61vaScript is
    /// /JavaScript. Writers have no reason to do that; files that hide something do.
    /// </summary>
    public PdfValue? Find(string key)
    {
        if (Get(key) is { } plain) return plain;
        foreach (var e in Entries) if (e.Key.Contains('#') && AttachmentReader.DecodeName(e.Key) == key) return e.Value;
        return null;
    }

    public bool IsType(string type) => Get("Type") is PdfName n && n.Encoded == type;
}

/// <summary>A stream: its dictionary and the data exactly as stored (still encoded).</summary>
internal sealed class PdfStream(List<KeyValuePair<string, PdfValue>> entries, ReadOnlyMemory<byte> data) : PdfDict(entries)
{
    public ReadOnlyMemory<byte> Data { get; } = data;
}

internal static class PdfValueExtensions
{
    public static string Describe(this PdfValue v) => v switch
    {
        PdfName n => "/" + n.Encoded,
        PdfNumber n => n.Text,
        PdfRef r => $"{r.Number} {r.Generation} R",
        PdfString s => Encoding.Latin1.GetString(s.Bytes),
        _ => v.GetType().Name,
    };
}

/// <summary>A reference to an object of the document being written (not of a read file): written as "n 0 R" as is.</summary>
internal sealed class PdfOutputRef(int id) : PdfValue
{
    public int Id { get; } = id;
}
