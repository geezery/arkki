using System.Globalization;
using Arkki.Pdf.Fonts;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>The Unicode Bidirectional Algorithm against Unicode's own conformance test, and what decides whether it is used at all.</summary>
internal static class BidiTests
{
    public static void Run()
    {
        string file = Environment.GetEnvironmentVariable("ARKKI_BIDI_TEST") ?? Path.Combine(TestData.Root, "tests", "Arkki.Tests", "Data", "Unicode", "BidiCharacterTest-part.txt");
        int done = 0;
        var wrong = new List<string>();
        foreach (string line in File.ReadLines(file))
        {
            if (line.Length == 0 || line[0] == '#') continue;
            string[] fields = line.Split(';');
            string text = string.Concat(fields[0].Split(' ').Select(h => char.ConvertFromUtf32(int.Parse(h, NumberStyles.HexNumber))));
            int level = fields[1] == "2" ? BidiText.BaseLevel(text) : int.Parse(fields[1]);
            byte[] byUnit = BidiText.Levels(text, level);
            // One level for each character, and none asked for those the algorithm removes.
            var levels = new List<byte>();
            for (int i = 0; i < text.Length; i += char.IsHighSurrogate(text[i]) ? 2 : 1) levels.Add(byUnit[i]);
            string[] wanted = fields[3].Split(' ');
            var kept = new List<int>();
            bool right = level == int.Parse(fields[2]) && levels.Count == wanted.Length;
            for (int i = 0; right && i < wanted.Length; i++)
            {
                if (wanted[i] == "x") continue;
                kept.Add(i);
                right = levels[i] == byte.Parse(wanted[i]);
            }
            if (right) right = string.Join(' ', BidiText.VisualOrder([.. kept.Select(i => (int)levels[i])]).Select(i => kept[i])) == fields[4];
            if (!right && wrong.Count < 3) wrong.Add(line);
            done++;
        }
        Check($"Unicode's test of the bidirectional algorithm ({done} cases)", done > 1500 && wrong.Count == 0, string.Join(" | ", wrong));

        Check("plain text does without it", !BidiText.Needed("Räksmörgås – “ok” €5 Привет 你好 👍"));
        Check("Hebrew, Arabic and Arabic digits need it", BidiText.Needed("abc ש") && BidiText.Needed("ش") && BidiText.Needed("١٢") && BidiText.Needed("👍 ש") && BidiText.Needed("\U0001E900"));
        Check("so does a character that only steers directions", new[] { "\u200E", "\u200F", "a\u202Bb", "\u2066+971 2\u2069", "👍\u2068" }.All(t => BidiText.Needed(t)));
        Equal("brackets have mirror images", ')', (char)UnicodeRanges.MirrorOf('('));

        // Isolates that open without end: beyond the depth the algorithm follows, none looks through the rest of the text.
        var clock = System.Diagnostics.Stopwatch.StartNew();
        byte[] deep = BidiText.Levels(new string('\u2068', 300_000) + "\u05D0", 0);
        Check("isolates opened by the hundred thousand are resolved soon", deep.Length == 300_001 && clock.Elapsed.TotalSeconds < 10, $"{clock.Elapsed.TotalSeconds:0} s");
    }
}
