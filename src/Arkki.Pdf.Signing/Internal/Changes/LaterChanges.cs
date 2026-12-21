using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Signing.Internal.Changes;

/// <summary>Judges what was done to a file after each of its signatures. An update several signatures precede is judged once.</summary>
internal sealed class LaterChanges(PdfReader reader, byte[] pdf)
{
    private readonly Dictionary<int, (List<string> Problems, bool Unknown)> _judged = [];
    private readonly Dictionary<int, PdfReader> _versions = [];
    private List<RevisionChain.Update>? _updates;
    private string? _broken;

    /// <summary>
    /// The verdict for a signature that covers the first <paramref name="end"/> bytes; <paramref name="first"/> is the least of those of all signatures.
    /// </summary>
    public (PdfLaterChanges Verdict, IReadOnlyList<string> Problems) After(string name, PdfDict signature, long end, long first)
    {
        int covered = Trim((int)end);
        if (RevisionChain.SkipWhite(pdf, covered) == pdf.Length) return (PdfLaterChanges.None, []);
        Try(() => _updates ??= RevisionChain.After(reader, pdf, Trim((int)first)), out string? broken);
        _broken ??= broken;
        if (_broken is not null) return (PdfLaterChanges.Unknown, [Sentence(_broken)]);
        int from = covered == Trim((int)first) ? 0 : _updates!.FindIndex(u => u.End == covered) + 1;
        if ((from == 0 && covered != Trim((int)first)) || !pdf.AsSpan(0, covered).EndsWith("%%EOF"u8))
            return (PdfLaterChanges.Unknown, ["The signature does not end where a version of the file ends."]);

        // The signature must have been in the version it covers, as it is now: one put in later covers less than it seems.
        bool there = false;
        Try(() => there = SignatureFields.Find(Version(covered)).Any(s => s.Name == name && Structure.Same(s.Signature.Get("ByteRange"), signature.Get("ByteRange"))
            && Structure.Same(Version(covered).Resolve(s.Signature.Get("Contents")), reader.Resolve(signature.Get("Contents")))), out string? unread);
        if (!there) return (PdfLaterChanges.Unknown, [unread is null ? "The signature is not in the version of the file it covers." : Sentence(unread)]);

        var problems = new List<string>();
        bool unknown = false;
        for (int i = from; i < _updates!.Count; i++)
        {
            var (found, unclear) = Judge(i);
            unknown |= unclear;
            foreach (string p in found) if (problems.Count < 100 && !problems.Contains(p)) problems.Add(p);
        }
        bool forbidden = Enumerable.Range(from, _updates.Count - from).Any(i => _judged[i] is { Unknown: false, Problems.Count: > 0 });
        return (forbidden ? PdfLaterChanges.NotPermitted : unknown ? PdfLaterChanges.Unknown : PdfLaterChanges.Permitted, problems);
    }

    private (List<string> Problems, bool Unknown) Judge(int index)
    {
        if (_judged.TryGetValue(index, out var known)) return known;
        RevisionChain.Update update = _updates![index];
        List<string> problems = [];
        Try(() =>
        {
            PdfReader before = Version(update.Start), after = Version(update.End);
            RevisionChain.CheckPlain(before, after, pdf, update);
            problems = UpdateJudge.Judge(before, after);
        }, out string? reason);
        return _judged[index] = reason is null ? ([.. problems.Select(Sentence)], false) : ([Sentence("a later change cannot be judged: " + reason)], true);
    }

    private PdfReader Version(int end)
    {
        if (_versions.TryGetValue(end, out PdfReader? open)) return open;
        if (_versions.Count >= 4) _versions.Clear(); // updates are judged in order: the last few are enough to keep
        return _versions[end] = PdfReader.OpenRevision(pdf.AsMemory(0, end));
    }

    private static void Try(Action action, out string? problem)
    {
        problem = null;
        try { action(); }
        catch (CannotJudgeException e) { problem = e.Message; }
        catch (Exception e) when (e is InvalidDataException or NotSupportedException or PdfPasswordException or FormatException or OverflowException or ArgumentException or IndexOutOfRangeException)
        {
            problem = "a version of the file cannot be read (" + e.Message.TrimEnd('.') + ")";
        }
    }

    private int Trim(int end)
    {
        while (end > 0 && PdfParser.IsWhite(pdf[end - 1])) end--;
        return end;
    }

    private static string Sentence(string text) => char.ToUpperInvariant(text[0]) + text[1..] + (text.EndsWith('.') ? "" : ".");
}
