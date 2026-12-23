using System.Text;
using System.Text.RegularExpressions;

namespace Arkki.Tests;

/// <summary>
/// Keeps the wiki's code examples true. An example in <c>docs/wiki</c> marked <c>&lt;!-- snippet: name --&gt;</c> is the
/// text of <c>#region name</c> in the recipe files beside this one, which are compiled and run by the tests. The test
/// fails when a page's example differs from its region, names a region that does not exist, or a region is used by no
/// page; <c>dotnet run --project tests/Arkki.Tests -- --update-docs</c> copies the regions into the pages.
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
    }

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
            if (updated == text) continue;
            File.WriteAllText(page, updated, new UTF8Encoding(false));
            changed++;
        }
        Console.WriteLine($"Updated the examples of {changed} wiki pages from {regions.Count} recipes.");
    }
}
