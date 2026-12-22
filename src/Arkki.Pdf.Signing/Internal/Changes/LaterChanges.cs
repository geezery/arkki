using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Signing.Internal.Changes;

/// <summary>Judges what was done to a file after each of its signatures. An update several signatures precede is judged once.</summary>
internal sealed class LaterChanges(PdfReader reader, byte[] pdf)
{
    /// <summary>
    /// The most bytes of versions read in judging one file's updates: each update is judged by reading the version before it
    /// whole. A file of many versions of many megabytes would otherwise keep the verifier busy for minutes.
    /// </summary>
    private const long MaxBytesRead = 64L * 1024 * 1024;

    /// <summary>The most bytes of signed versions opened to see that each signature was in its own.</summary>
    private const long MaxBytesOpened = 1024L * 1024 * 1024;

    private readonly Dictionary<(int Start, int End), (List<string> Problems, bool Unknown)> _judged = [];
    private readonly Dictionary<int, (List<RevisionChain.Update>? Updates, string? Broken)> _chains = [];
    private readonly Dictionary<int, PdfReader> _versions = [];
    private long _bytesRead, _bytesOpened;

    /// <summary>The verdict for a signature that covers the first <paramref name="end"/> bytes.</summary>
    public (PdfLaterChanges Verdict, IReadOnlyList<string> Problems) After(string name, PdfDict signature, long end)
    {
        int covered = Trim((int)end);
        if (RevisionChain.SkipWhite(pdf, covered) == pdf.Length) return (PdfLaterChanges.None, []);
        if (!pdf.AsSpan(0, covered).EndsWith("%%EOF"u8))
            return (PdfLaterChanges.Unknown, ["The signature does not end where a version of the file ends."]);
        // Each signature's updates are found from its own end, so that one signature of an odd shape cannot make every
        // other signature's verdict unknown.
        if (!_chains.TryGetValue(covered, out var chain))
        {
            List<RevisionChain.Update>? found = null;
            Try(() =>
            {
                if ((_bytesOpened += covered) > MaxBytesOpened) throw new CannotJudgeException("the file has too many versions, or too large ones, to judge");
                found = RevisionChain.After(reader, pdf, covered);
            }, out string? broken);
            _chains[covered] = chain = (found, broken);
        }
        if (chain.Broken is not null) return (PdfLaterChanges.Unknown, [Sentence(chain.Broken)]);

        // The signature must have been in the version it covers, as it is now: one put in later covers less than it seems.
        bool there = false;
        Try(() => there = SignatureFields.Find(Version(covered)).Any(s => s.Name == name && Structure.Same(s.Signature.Get("ByteRange"), signature.Get("ByteRange"))
            && Structure.Same(Version(covered).Resolve(s.Signature.Get("Contents")), reader.Resolve(signature.Get("Contents")))), out string? unread);
        if (!there) return (PdfLaterChanges.Unknown, [unread is null ? "The signature is not in the version of the file it covers." : Sentence(unread)]);

        var problems = new List<string>();
        bool unknown = false;
        foreach (RevisionChain.Update update in chain.Updates!)
        {
            var (found, unclear) = Judge(update);
            unknown |= unclear;
            foreach (string p in found) if (problems.Count < 100 && !problems.Contains(p)) problems.Add(p);
            // The first update that broke what the signature allows decides; what came after it cannot mend it.
            if (!unclear && found.Count > 0) return (PdfLaterChanges.NotPermitted, problems);
        }
        return (unknown ? PdfLaterChanges.Unknown : PdfLaterChanges.Permitted, problems);
    }

    private (List<string> Problems, bool Unknown) Judge(RevisionChain.Update update)
    {
        if (_judged.TryGetValue((update.Start, update.End), out var known)) return known;
        List<string> problems = [];
        Try(() =>
        {
            if ((_bytesRead += update.Start) > MaxBytesRead) throw new CannotJudgeException("the file has too many versions, or too large ones, to judge");
            PdfReader before = Version(update.Start), after = Version(update.End);
            RevisionChain.CheckPlain(before, after, pdf, update);
            problems = UpdateJudge.Judge(before, after);
        }, out string? reason);
        return _judged[(update.Start, update.End)] = reason is null ? ([.. problems.Select(Sentence)], false) : ([Sentence("a later change cannot be judged: " + reason)], true);
    }

    private PdfReader Version(int end)
    {
        if (_versions.TryGetValue(end, out PdfReader? open)) return open;
        if (_versions.Count >= 4) _versions.Clear(); // updates are judged in order: the last few are enough to keep
        return _versions[end] = PdfReader.OpenRevision(pdf.AsMemory(0, end), reader.Options);
    }

    private static void Try(Action action, out string? problem)
    {
        problem = null;
        try { action(); }
        catch (CannotJudgeException e) { problem = e.Message; }
        // A limit the application set is not damage: it refuses the whole file, as it does where the file is opened.
        catch (Exception e) when (e is InvalidDataException or NotSupportedException or PdfPasswordException or FormatException or OverflowException or ArgumentException or IndexOutOfRangeException
            && !ReaderLimit.IsLimit(e))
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
