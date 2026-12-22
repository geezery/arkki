using System.IO.Compression;

namespace Arkki.Pdf.Internal;

/// <summary>
/// Where objects go: a new file being saved (<see cref="PdfWriter"/>) or an incremental update of an existing one
/// (<see cref="IncrementalUpdate"/>). A font writes itself through this, so the same code embeds it in either.
/// </summary>
internal interface IObjectSink
{
    /// <summary>The number of a new object, to be given its value later.</summary>
    int Reserve();

    /// <summary>Gives a reserved number an object whose body is already serialized.</summary>
    void Object(int id, ReadOnlySpan<byte> body);

    /// <summary>Gives a reserved number a stream; <paramref name="dictEntries"/> are its entries without /Length and /Filter.</summary>
    void Stream(int id, string dictEntries, ReadOnlySpan<byte> data, bool compress);
}

/// <summary>Writes the objects of an incremental update, compressing streams with Flate when asked.</summary>
internal sealed class UpdateSink(IncrementalUpdate update) : IObjectSink
{
    public int Reserve() => update.Reserve();

    public void Object(int id, ReadOnlySpan<byte> body) => update.Put(id, body);

    public void Stream(int id, string dictEntries, ReadOnlySpan<byte> data, bool compress)
    {
        if (!compress)
        {
            update.PutStream(id, dictEntries, data);
            return;
        }
        using var ms = new MemoryStream(Math.Max(64, data.Length / 2));
        using (var z = new ZLibStream(ms, CompressionLevel.Optimal, leaveOpen: true)) z.Write(data);
        update.PutStream(id, dictEntries + " /Filter /FlateDecode", ms.GetBuffer().AsSpan(0, (int)ms.Length));
    }
}
