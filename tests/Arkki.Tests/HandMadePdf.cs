using System.Text;

namespace Arkki.Tests;

/// <summary>
/// PDF files written by hand, object by object, for structures Arkki itself never writes: name trees with kids,
/// named destinations, form XObjects, crop boxes, and the traps of a hostile file.
/// </summary>
internal static class HandMadePdf
{
    public const string Catalog = "<< /Type /Catalog /Pages 2 0 R >>";

    /// <summary>A file of the given objects, numbered from 1, with a cross-reference table; object 1 is the catalog.</summary>
    public static byte[] Build(params string[] objects)
    {
        var b = new StringBuilder("%PDF-1.7\n");
        var offsets = new List<int>();
        foreach (string o in objects)
        {
            offsets.Add(b.Length);
            b.Append($"{offsets.Count} 0 obj\n{o}\nendobj\n");
        }
        int xref = b.Length;
        b.Append($"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n");
        foreach (int o in offsets) b.Append($"{o:D10} 00000 n \n");
        b.Append($"trailer\n<< /Size {objects.Length + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return Encoding.Latin1.GetBytes(b.ToString());
    }

    /// <summary>A stream object with the given dictionary entries and data (Latin-1).</summary>
    public static string Stream(string entries, string data) => $"<< {entries} /Length {data.Length} >>\nstream\n{data}\nendstream";

    /// <summary>The page tree of one or more pages (objects 2 and 3 onwards) whose page objects are given whole.</summary>
    public static string Pages(params int[] kids) => $"<< /Type /Pages /Kids [{string.Join(" ", kids.Select(k => $"{k} 0 R"))}] /Count {kids.Length} >>";
}
