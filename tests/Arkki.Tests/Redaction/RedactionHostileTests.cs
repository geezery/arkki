using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;
using static Arkki.Tests.HandMadePdf;
using static Arkki.Tests.RedactionTextTests;

namespace Arkki.Tests;

/// <summary>
/// Content made to mislead ends in a refusal, never in a file that still holds marked text: what the redactor cannot
/// follow exactly, it does not write.
/// </summary>
internal static class RedactionHostileTests
{
    // The secret on the line at y 700, and the area over it.
    private const string Line = "BT /F1 10 Tf 100 700 Td (" + Secret + ") Tj ET";

    public static void Run()
    {
        Refusals();
        Misleading();
        Annotations();
        Fuzz();
    }

    private static PdfRedactionResult RedactLine(byte[] pdf) => PdfRedactor.Redact(pdf, plan => plan.Area(0, 95, 90, 70, 14));

    private static void Refusals()
    {
        Throws<InvalidDataException>("hostile: text outside a text object", () => RedactLine(Page("/F1 10 Tf (" + Secret + ") Tj")));
        Throws<InvalidDataException>("hostile: a text object inside another", () => RedactLine(Page("BT BT /F1 10 Tf 100 700 Td (" + Secret + ") Tj ET ET")));
        Throws<InvalidDataException>("hostile: a stray delimiter", () => RedactLine(Page(Line + " ) ")));
        Throws<InvalidDataException>("hostile: an operator with operands it does not take", () => RedactLine(Page("BT /F1 10 Tf 100 Td (" + Secret + ") Tj ET")));
        Throws<InvalidDataException>("hostile: a path interrupted by q", () => RedactLine(Page("10 10 m q 20 20 l S Q " + Line)));
        Throws<InvalidDataException>("hostile: an inline image whose data does not end where it says", () => RedactLine(Page("BI /W 4 /H 4 /CS /G /BPC 8 ID abc EI " + Line)));
        Throws<InvalidDataException>("hostile: an inline image whose end cannot be found for certain", () => RedactLine(Page("BI /W 4 /H 4 /CS /G /BPC 8 /F /LZW ID abc EI " + Line)));

        string self = Stream("/Type /XObject /Subtype /Form /BBox [0 0 600 800] /Resources << /XObject << /Me 7 0 R >> >>", "/Me Do");
        Throws<InvalidDataException>("hostile: a form that paints itself", () => RedactLine(Page("/Me Do " + Line, "/XObject << /Me 7 0 R >>", "", self)));

        byte[] unknown = Build(Catalog, Pages(3), "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Resources << >> /Contents 4 0 R >>",
            Stream("/Filter /NoSuchDecode", "\u0080\u000b\u0060\u0050"));
        Throws<NotSupportedException>("hostile: content in a filter Arkki does not decode", () => RedactLine(unknown));
    }

    private static void Misleading()
    {
        // Operator names inside strings are strings; unbalanced state is put right; a comment holding the words goes.
        string content = "Q Q q q BT /F1 10 Tf 100 600 Td (ET /F1 0 Tf) Tj ET\n% " + Secret + " in a comment\n" + Line + "\nq 5 0 0 5 0 0 cm";
        PdfRedactionResult result = RedactLine(Page(content));
        string streams = DecodedStreams(result.Pdf);
        Check("misleading: the secret is gone", !streams.Contains("789A"), streams);
        Check("misleading: an operator name in a string stays a string", streams.Contains("(ET /F1 0 Tf) Tj"));
        // The page left three states open and scaled by five: the box is still drawn where the area is.
        var boxes = RedactionPathTests.Paths(result.Pdf).Where(p => p.Op == "f").ToList();
        Check("misleading: the box stands on the area whatever the page left open",
            boxes.Count == 1 && boxes[0].Subpaths[0].Any(p => Math.Abs(p.X - 95) < 1e-6 && Math.Abs(p.Y - 696) < 1e-6),
            string.Join(" ", boxes.SelectMany(b => b.Subpaths[0])));

        // An unknown operator with the words as its operand goes.
        PdfRedactionResult unknown = RedactLine(Page("(" + Secret + ") Zz " + Line));
        Check("misleading: an operator no PDF defines goes with its operands", !DecodedStreams(unknown.Pdf).Contains("789A"));

        // Content split over two streams in the middle of a text object is read as one.
        byte[] split = Build(Catalog, Pages(3), "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Resources << /Font << /F1 5 0 R >> >> /Contents [4 0 R 6 0 R] >>",
            Stream("", "BT /F1 10 Tf 100 700 Td (12345"), Widths(), Stream("", "6-789A) Tj ET"));
        Check("misleading: a string across two streams", !DecodedStreams(RedactLine(split).Pdf).Contains("789A"));
    }

    private static void Annotations()
    {
        // A note on the area, a note elsewhere quoting the words, a link elsewhere, a popup of the note that goes.
        string note = "<< /Type /Annot /Subtype /Text /Rect [100 695 120 715] /Contents (A note) /Popup 9 0 R >>";
        string quoting = "<< /Type /Annot /Subtype /Text /Rect [400 100 420 120] /Contents (About " + Secret + ") >>";
        string link = "<< /Type /Annot /Subtype /Link /Rect [400 300 450 320] /A << /S /URI /URI (https://example.com/) >> >>";
        string popup = "<< /Type /Annot /Subtype /Popup /Rect [400 500 500 600] /Parent 7 0 R >>";
        byte[] source = Page(Line, "", "/Annots [7 0 R 8 0 R 10 0 R 9 0 R]", note, quoting, popup, link);
        PdfRedactionResult result = PdfRedactor.Redact(source, plan => plan.Text(Secret));
        PdfReader after = PdfReader.Open(result.Pdf);
        var kinds = after.GetAnnotations(0).Select(a => a.Subtype).ToList();
        Check("annotations: only the link stays", kinds.SequenceEqual(["Link"]), string.Join(",", kinds));
        Equal("annotations: the note on the area is counted", 1, result.Areas[0].Annotations);
        Equal("annotations: the note quoting the words is counted", 1, result.AnnotationsWithText);
        Check("annotations: no byte of the words", !Encoding.Latin1.GetString(result.Pdf).Contains(Secret));
    }

    /// <summary>
    /// Mutated content streams around the secret: each redaction ends in a refusal or in a file in which neither the
    /// extractor nor a byte search finds the secret.
    /// </summary>
    private static void Fuzz()
    {
        int iterations = int.TryParse(Environment.GetEnvironmentVariable("ARKKI_FUZZ_ITERATIONS"), out int n) ? n : 150;
        var rng = new Random(int.TryParse(Environment.GetEnvironmentVariable("ARKKI_FUZZ_SEED"), out int sd) ? sd : 20261222);
        string[] seeds =
        [
            "q 1 0 0 1 0 0 cm BT /F1 10 Tf 100 700 Td [(AB) -200 (" + Secret + ") 50 (CD)] TJ ET Q",
            "BT /F1 10 Tf 2 Tc 12 TL 100 712 Td (x) Tj (" + Secret + ") ' ET 10 10 m 200 700 l S",
            "/Span << /ActualText (" + Secret + ") >> BDC " + Line + " EMC BI /W 1 /H 1 /CS /G /BPC 8 ID \u00c8 EI",
        ];
        string[] pieces = ["q", "Q", "BT", "ET", "Tj", "TJ", "(", ")", "[", "]", "<<", ">>", "0", "-1", "1e9", "%", "/F1", "Tf", "cm", "Td", "Tm", "Do", "BI", "ID", "EI", "re", "W", "n", "\n", " "];
        int refused = 0, written = 0;
        var failures = new List<string>();
        for (int i = 0; i < iterations; i++)
        {
            string content = seeds[i % seeds.Length];
            int edits = 1 + rng.Next(4);
            for (int k = 0; k < edits; k++)
            {
                int at = rng.Next(content.Length + 1);
                content = rng.Next(3) switch
                {
                    0 => content.Insert(at, " " + pieces[rng.Next(pieces.Length)] + " "),
                    1 when content.Length > at + 1 => content.Remove(at, 1 + rng.Next(Math.Min(4, content.Length - at - 1))),
                    _ => content.Insert(at, ((char)rng.Next(32, 127)).ToString()),
                };
            }
            try
            {
                PdfRedactionResult r = RedactLine(Page(content));
                written++;
                if (CharacterInArea(r.Pdf)) failures.Add("a character in the area: " + content);
                else if (DecodedStreams(r.Pdf).Contains("789A") && content.Contains("789A") && !Survives(content)) failures.Add(content);
            }
            catch (Exception e) when (e is InvalidDataException or NotSupportedException or InvalidOperationException) { refused++; }
            catch (Exception e) { failures.Add($"{e.GetType().Name}: {e.Message} in {content}"); }
        }
        Check($"fuzz: {iterations} mutated streams end in a refusal or a clean file ({refused} refused, {written} written)", failures.Count == 0,
            string.Join("\n  ", failures.Take(5)));
    }

    /// <summary>
    /// True when the secret's bytes may rightly stay: the mutation moved some of it out of the area, or out of the text
    /// (into a name or a string the page never shows). The extractor is the judge of what shows where.
    /// </summary>
    private static bool Survives(string content)
    {
        try
        {
            PdfReader reader = PdfReader.Open(Page(content));
            var matches = reader.SearchText(0, Secret);
            return matches.Count == 0 || matches.Any(m => m.Boxes.Any(b => b.X < 95 || b.Right > 165 || b.Y < 90 || b.Bottom > 104));
        }
        catch (Exception) { return true; }
    }

    /// <summary>True when the extractor finds a character of the redacted page in the area (an edge's touch aside).</summary>
    private static bool CharacterInArea(byte[] pdf)
    {
        foreach (PdfTextRun run in PdfReader.Open(pdf).ExtractTextRuns(0))
            for (int k = 0; k < run.Text.Length; k++)
            {
                if (char.IsWhiteSpace(run.Text[k])) continue;
                PdfBox b = run.Slice(k, 1).Box;
                if (b.Right > 95.01 && b.X < 164.99 && b.Bottom > 90.01 && b.Y < 103.99) return true;
            }
        return false;
    }
}
