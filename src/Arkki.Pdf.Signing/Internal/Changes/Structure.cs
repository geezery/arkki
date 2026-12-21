using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Signing.Internal.Changes;

/// <summary>Raised inside the judging of changes when the file cannot be judged; it never leaves it.</summary>
internal sealed class CannotJudgeException(string reason) : Exception(reason);

/// <summary>Comparing parsed values as they are written, without following references.</summary>
internal static class Structure
{
    public static bool Same(PdfValue? a, PdfValue? b)
    {
        if (ReferenceEquals(a, b)) return true;
        switch (a, b)
        {
            case (null or PdfNull, null or PdfNull): return true;
            case (PdfBool x, PdfBool y): return x.Value == y.Value;
            case (PdfNumber x, PdfNumber y): return x.Text == y.Text;
            case (PdfName x, PdfName y): return x.Encoded == y.Encoded;
            case (PdfString x, PdfString y): return x.Bytes.AsSpan().SequenceEqual(y.Bytes);
            case (PdfRef x, PdfRef y): return x.Number == y.Number && x.Generation == y.Generation;
            case (PdfArray x, PdfArray y):
                if (x.Items.Count != y.Items.Count) return false;
                for (int i = 0; i < x.Items.Count; i++) if (!Same(x.Items[i], y.Items[i])) return false;
                return true;
            case (PdfDict x, PdfDict y):
                if (x is PdfStream != y is PdfStream) return false;
                if (x is PdfStream s && !s.Data.Span.SequenceEqual(((PdfStream)y).Data.Span)) return false;
                return ChangedKeys(x, y).Count == 0;
            default: return false;
        }
    }

    /// <summary>The keys whose values differ, added and removed ones included, in the order of the new dictionary.</summary>
    public static List<string> ChangedKeys(PdfDict before, PdfDict after)
    {
        var old = new Dictionary<string, PdfValue>();
        foreach (var e in before.Entries) old[e.Key] = e.Value;
        var changed = new List<string>();
        foreach (var e in after.Entries)
        {
            old.Remove(e.Key, out PdfValue? was);
            if (!Same(was, e.Value)) changed.Add(e.Key);
        }
        foreach (var e in old) if (e.Value is not PdfNull) changed.Add(e.Key);
        return changed;
    }
}
