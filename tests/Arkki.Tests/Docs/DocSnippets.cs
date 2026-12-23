using System.Text;
using System.Text.RegularExpressions;

namespace Arkki.Tests;

/// <summary>
/// Keeps the wiki's code examples true. An example in <c>docs/wiki</c> marked <c>&lt;!-- snippet: name --&gt;</c> is the
/// text of <c>#region name</c> in the recipe files beside this one, which are compiled and run by the tests. The test
/// fails when a page's example differs from its region, names a region that does not exist, or a region is used by no
/// page. The contents list under <c>&lt;!-- contents --&gt;</c> is kept the same way, from the page's headings.
/// <c>dotnet run --project tests/Arkki.Tests -- --update-docs</c> copies both into the pages.
/// </summary>
internal static partial class DocSnippets
{
    private static string WikiDir => Path.Combine(TestData.Root, "docs", "wiki");
    private static string RecipeDir => Path.Combine(TestData.Root, "tests", "Arkki.Tests", "Docs");

    [GeneratedRegex(@"^[ \t]*#region (?<name>[A-Za-z0-9-]+)[ \t]*\r?\n(?<body>.*?)\r?\n[ \t]*#endregion", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex RegionPattern();

    [GeneratedRegex(@"<!-- snippet: (?<name>[A-Za-z0-9-]+) -->\r?\n```csharp\r?\n(?:(?<body>.*?)\r?\n)??```", RegexOptions.Singleline)]
    private static partial Regex SnippetPattern();

    /// <summary>Every region of the recipe files, by name, dedented.</summary>
    public static SortedDictionary<string, string> Regions()
    {
        var regions = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (string file in Directory.GetFiles(RecipeDir, "Recipes*.cs").Order(StringComparer.Ordinal))
            foreach (Match m in RegionPattern().Matches(File.ReadAllText(file)))
                if (!regions.TryAdd(m.Groups["name"].Value, Dedent(m.Groups["body"].Value)))
                    throw new InvalidOperationException($"The region '{m.Groups["name"].Value}' is defined twice.");
        return regions;
    }

    private static string Dedent(string code)
    {
        string[] lines = code.Replace("\r\n", "\n").Split('\n');
        int indent = lines.Where(l => l.Trim().Length > 0).Select(l => l.Length - l.TrimStart().Length).DefaultIfEmpty(0).Min();
        return string.Join("\n", lines.Select(l => l.Length >= indent ? l[indent..].TrimEnd() : l.Trim()));
    }

    private static IEnumerable<string> Pages() => Directory.GetFiles(WikiDir, "*.md").Where(p => !Path.GetFileName(p).StartsWith("API-", StringComparison.Ordinal)).Order(StringComparer.Ordinal);

    /// <summary>The test: every marked example is its region, and every region is shown somewhere.</summary>
    public static void Run()
    {
        SortedDictionary<string, string> regions = Regions();
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (string page in Pages())
        {
            string text = File.ReadAllText(page).Replace("\r\n", "\n");
            foreach (Match m in SnippetPattern().Matches(text))
            {
                string name = m.Groups["name"].Value;
                used.Add(name);
                if (!regions.TryGetValue(name, out string? region))
                {
                    Assert.Check($"{Path.GetFileName(page)}: the example '{name}' has a region", false);
                    continue;
                }
                Assert.Check($"{Path.GetFileName(page)}: the example '{name}' is the compiled one (run the tests with --update-docs)", m.Groups["body"].Value == region,
                    m.Groups["body"].Value);
            }
        }
        foreach (string name in regions.Keys) Assert.Check($"the recipe '{name}' is shown in the wiki", used.Contains(name));
        Links();
        Layout();
        Recipes.RunAll();
    }

    [GeneratedRegex(@"\[\[(?:[^\]|]*\|)?(?<page>[^\]|]+)\]\]")]
    private static partial Regex WikiLinkPattern();

    [GeneratedRegex(@"\]\((?<page>[A-Za-z0-9_-]+)(?:#[^)]*)?\)")]
    private static partial Regex PageLinkPattern();

    /// <summary>
    /// Every link to a page ([[Page Name]], [[Text|Page-Name]] or [Text](Page-Name)) leads to one that exists, and no
    /// table row holds the form with a bar: GitHub ends the cell at the bar and shows the brackets as text.
    /// </summary>
    private static void Links()
    {
        var pages = new HashSet<string>(Directory.GetFiles(WikiDir, "*.md").Select(Path.GetFileNameWithoutExtension)!, StringComparer.OrdinalIgnoreCase);
        foreach (string file in Directory.GetFiles(WikiDir, "*.md").Order(StringComparer.Ordinal))
        {
            string text = File.ReadAllText(file);
            string? broken = text.Split('\n').FirstOrDefault(l => l.StartsWith('|') && WikiLinkPattern().Matches(l).Any(m => m.Value.Contains('|')));
            Assert.Check($"{Path.GetFileName(file)}: no table row has a [[text|page]] link", broken is null, broken);
            foreach (Match m in WikiLinkPattern().Matches(text).Concat(PageLinkPattern().Matches(text)))
            {
                string target = m.Groups["page"].Value.Trim().Replace(' ', '-');
                Assert.Check($"{Path.GetFileName(file)}: the link {m.Value} leads to a page", pages.Contains(target));
            }
        }

        // Links to a heading, of the same page or of another.
        var anchors = Directory.GetFiles(WikiDir, "*.md").ToDictionary(f => Path.GetFileNameWithoutExtension(f), f => Headings(File.ReadAllText(f)).Select(h => h.Anchor).ToHashSet(), StringComparer.OrdinalIgnoreCase);
        foreach (string file in Directory.GetFiles(WikiDir, "*.md").Order(StringComparer.Ordinal))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            string[] broken = [.. AnchorLinkPattern().Matches(File.ReadAllText(file))
                .Where(m => !anchors.TryGetValue(m.Groups["page"].Length > 0 ? m.Groups["page"].Value : name, out var there) || !there.Contains(m.Groups["anchor"].Value))
                .Select(m => m.Value).Distinct()];
            Assert.Check($"{name}: every link to a heading finds it", broken.Length == 0, string.Join(" ", broken));
        }
    }

    [GeneratedRegex(@"\]\((?<page>[A-Za-z0-9_-]*)#(?<anchor>[^)]+)\)")]
    private static partial Regex AnchorLinkPattern();

    /// <summary>The widest line of code a wiki page shows without a scroll bar.</summary>
    private const int CodeWidth = 105;

    /// <summary>How a page reads on GitHub: code that fits the page, table headers with words, and a contents list on a long page.</summary>
    private static void Layout()
    {
        foreach (string file in (string[])[.. Pages(), Path.Combine(TestData.Root, "README.md")])
        {
            string name = Path.GetFileName(file), text = File.ReadAllText(file).Replace("\r\n", "\n");
            string[] lines = text.Split('\n');
            // Only C# is held to the width: program output is shown as it is.
            bool code = false;
            string? wide = null, headless = null;
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].TrimStart().StartsWith("```", StringComparison.Ordinal)) code = !code && lines[i].Contains("csharp", StringComparison.Ordinal);
                else if (code && lines[i].Length > CodeWidth) wide ??= lines[i];
                if (lines[i].StartsWith("|--", StringComparison.Ordinal) && i > 0 && lines[i - 1].Replace("|", "").Trim().Length == 0) headless ??= $"line {i}";
            }
            Assert.Check($"{name}: no line of code is wider than {CodeWidth} characters", wide is null, wide);
            Assert.Check($"{name}: every table has a header", headless is null, headless);
            if (name == "README.md") continue;
            Assert.Check($"{name}: the contents list has the page's headings (run the tests with --update-docs)", WithContents(text) == text);
            Assert.Check($"{name}: a long page has a contents list", lines.Length < 150 || text.Contains("](#", StringComparison.Ordinal));
        }
    }

    /// <summary>The headings of a page with the anchors GitHub gives them; code is passed over.</summary>
    private static List<(int Level, string Text, string Anchor)> Headings(string text)
    {
        var headings = new List<(int, string, string)>();
        var anchors = new HeadingAnchors();
        bool code = false;
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal)) code = !code;
            if (code || HeadingPattern().Match(line) is not { Success: true } m) continue;
            string words = m.Groups["text"].Value;
            headings.Add((m.Groups["level"].Length, words, anchors.Next(words.Replace("&lt;", "<").Replace("&gt;", ">"))));
        }
        return headings;
    }

    [GeneratedRegex(@"^(?<level>#{1,6}) (?<text>.+)$")]
    private static partial Regex HeadingPattern();

    [GeneratedRegex(@"(?<mark><!-- contents(?<full>: full)? -->\n)(?:(?:\*\*On this page:\*\* )?(?: *- )?\[[^\n]*\]\(#[^\n]*\n)*")]
    private static partial Regex ContentsPattern();

    /// <summary>The page with its contents list written from its headings: the main ones in a paragraph, or with "full" all in a list.</summary>
    private static string WithContents(string text) => ContentsPattern().Replace(text, m =>
    {
        bool full = m.Groups["full"].Success;
        var links = Headings(text).Where(h => h.Level == 2 || (full && h.Level == 3)).Select(h => (h.Level, Link: $"[{h.Text}](#{h.Anchor})"));
        return m.Groups["mark"].Value + (full
            ? string.Concat(links.Select(l => (l.Level == 3 ? "  - " : "- ") + l.Link + "\n"))
            : "**On this page:** " + string.Join(" ·\n", links.Select(l => l.Link)) + "\n");
    });

    /// <summary>Copies every region into the pages that show it.</summary>
    public static void Update()
    {
        SortedDictionary<string, string> regions = Regions();
        int changed = 0;
        foreach (string page in Pages())
        {
            string text = File.ReadAllText(page).Replace("\r\n", "\n");
            // A block that holds a fence of its own is one that ran on into the next: it is left for a person to mend.
            string updated = SnippetPattern().Replace(text, m =>
                !m.Groups["body"].Value.Contains("```", StringComparison.Ordinal) && regions.TryGetValue(m.Groups["name"].Value, out string? region)
                    ? $"<!-- snippet: {m.Groups["name"].Value} -->\n```csharp\n{region}\n```"
                    : m.Value);
            updated = WithContents(updated);
            if (updated == text) continue;
            File.WriteAllText(page, updated, new UTF8Encoding(false));
            changed++;
        }
        Console.WriteLine($"Updated the examples of {changed} wiki pages from {regions.Count} recipes.");
    }
}
