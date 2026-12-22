using System.Text.RegularExpressions;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// The house rules of CONTRIBUTING.md that can be checked by reading the source: no library file longer than 500 lines,
/// and one public type per file.
/// </summary>
internal static partial class SourceRuleTests
{
    public static void Run()
    {
        var tooLong = new List<string>();
        var shared = new List<string>();
        foreach (string file in Directory.GetFiles(Path.Combine(TestData.Root, "src"), "*.cs", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)) continue;
            string[] lines = File.ReadAllLines(file);
            string name = Path.GetRelativePath(TestData.Root, file).Replace('\\', '/');
            if (lines.Length > 500) tooLong.Add($"{name} ({lines.Length})");
            // A type declared at the left margin is a top-level one; nested types are indented.
            int types = lines.Count(l => TopLevelPublicType().IsMatch(l));
            if (types > 1) shared.Add($"{name} ({types})");
        }
        Check("no library file is longer than 500 lines", tooLong.Count == 0, string.Join(", ", tooLong));
        Check("each public type is in a file of its own", shared.Count == 0, string.Join(", ", shared));
    }

    [GeneratedRegex(@"^public\s+(?:(?:sealed|static|abstract|readonly|partial|unsafe|ref)\s+)*(?:class|record|struct|interface|enum|delegate)\b")]
    private static partial Regex TopLevelPublicType();
}
