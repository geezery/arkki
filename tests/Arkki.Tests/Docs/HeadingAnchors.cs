using System.Text.RegularExpressions;

namespace Arkki.Tests;

/// <summary>
/// The anchors GitHub gives the headings of one page: lower case, letters, digits and hyphens for spaces, and a number
/// after one that the page already has. Ask for them in the page's order.
/// </summary>
internal sealed class HeadingAnchors
{
    private readonly Dictionary<string, int> _seen = new(StringComparer.Ordinal);

    public string Next(string heading)
    {
        string first = Regex.Replace(heading.ToLowerInvariant(), @"[^\p{L}\p{N} _-]", "").Replace(' ', '-');
        string anchor = first;
        while (_seen.ContainsKey(anchor)) anchor = $"{first}-{++_seen[first]}";
        _seen[anchor] = 0;
        return anchor;
    }
}
