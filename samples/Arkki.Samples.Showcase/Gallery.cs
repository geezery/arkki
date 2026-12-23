using System.Net;
using System.Text;

namespace Arkki.Samples.Showcase;

/// <summary>
/// The two lists of the showcase, made from <see cref="ShowcaseCatalog"/>: a page for the website and a table for the repository.
/// The tests compare both with the catalog, so neither can fall behind it.
/// </summary>
public static class Gallery
{
    private const string Repository = "https://github.com/geezery/arkki/blob/main/";
    private const string Project = "samples/Arkki.Samples.Showcase/";

    /// <summary>The features in the order the filter shows them: what most documents use comes first.</summary>
    public static IReadOnlyList<string> Features { get; } =
        [.. ShowcaseCatalog.Items.SelectMany(i => i.Tags).GroupBy(t => t).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key)];

    /// <summary>Fills in the page <paramref name="template"/>, whose styles are its own, between its two pairs of markers.</summary>
    public static string Html(string template) => Between(Between(template, "filter", Filter()), "cards", Cards());

    /// <summary>The table for docs/showcase.</summary>
    public static string Markdown()
    {
        var o = new StringBuilder("""
            # Showcase

            Documents made with Arkki, each by one file of code in
            [`samples/Arkki.Samples.Showcase`](../../samples/Arkki.Samples.Showcase). The people and companies in them are made up.
            The tests build every document again and compare it with the file here, check it with qpdf, and check
            the standards it claims with veraPDF and, for e-invoices, Mustang. The same with a filter by feature:
            [the gallery](https://geezery.github.io/arkki/gallery.html).

            `dotnet run --project samples/Arkki.Samples.Showcase` writes them all; `-- --examples` prints what the
            examples without a page of their own say: reading, searching, layout reports and checking signatures.
            This page is made from the catalog: `dotnet run --project tests/Arkki.Tests -- --update-showcase`.

            | | Document | What it shows |
            |---|---|---|

            """.ReplaceLineEndings("\n"));
        foreach (ShowcaseItem i in ShowcaseCatalog.Items)
            o.Append($"| <a href=\"{i.Name}.pdf\"><img src=\"preview/{i.Name}.jpg\" width=\"150\" alt=\"\"></a> | **[{i.Title}]({i.Name}.pdf)**<br>[code](../../{Project}{i.Source}){(i.Json is { } json ? $", [template](../../{Project}{json.Template}), [data](../../{Project}{json.Data})" : "")} | {i.Shows}{Key(i)}<br>{string.Join(" · ", i.Tags)} |\n");
        return o.ToString();
    }

    private static string Filter()
    {
        var o = new StringBuilder();
        o.Append($"    <button type=\"button\" aria-pressed=\"true\" data-tag=\"\">All <span>{ShowcaseCatalog.Items.Count}</span></button>\n");
        foreach (string tag in Features) o.Append($"    <button type=\"button\" aria-pressed=\"false\" data-tag=\"{Text(tag)}\">{Text(tag)} <span>{ShowcaseCatalog.Items.Count(i => i.Tags.Contains(tag))}</span></button>\n");
        return o.ToString();
    }

    private static string Cards()
    {
        var o = new StringBuilder();
        foreach (ShowcaseItem i in ShowcaseCatalog.Items)
        {
            string file = $"showcase/{i.Name}.pdf";
            o.Append($"    <li id=\"{i.Name}\" data-tags=\"{Text(string.Join("|", i.Tags))}\">\n");
            o.Append($"      <a class=\"sheet\" href=\"{file}\" tabindex=\"-1\" aria-hidden=\"true\"><img src=\"showcase/preview/{i.Name}.jpg\" alt=\"\" loading=\"lazy\"></a>\n");
            o.Append($"      <h2><a href=\"{file}\">{Text(i.Title)}</a></h2>\n");
            o.Append($"      <p>{Text(i.Shows + Key(i))}</p>\n");
            o.Append($"      <ul class=\"tags\" aria-label=\"Features\">{string.Concat(i.Tags.Select(t => $"<li>{Text(t)}</li>"))}</ul>\n");
            o.Append($"      <div class=\"go\"><a href=\"{file}\" aria-label=\"Open the PDF: {Text(i.Title)}\">Open the PDF</a><a href=\"{Repository}{Project}{i.Source}\" aria-label=\"See the code: {Text(i.Title)}\">See the code</a>{Json(i)}</div>\n");
            o.Append("    </li>\n");
        }
        return o.ToString();
    }

    private static string Json(ShowcaseItem i) => i.Json is not { } json ? "" :
        $"<a href=\"{Repository}{Project}{json.Template}\" aria-label=\"Template: {Text(i.Title)}\">Template</a><a href=\"{Repository}{Project}{json.Data}\" aria-label=\"Data: {Text(i.Title)}\">Data</a>";

    private static string Key(ShowcaseItem i) => i.Password is null ? "" : $" The password is {i.Password}.";

    private static string Text(string s) => WebUtility.HtmlEncode(s);

    private static string Between(string page, string name, string content)
    {
        string start = $"<!-- {name} -->\n", end = $"    <!-- /{name} -->";
        int from = page.IndexOf(start, StringComparison.Ordinal), to = page.IndexOf(end, StringComparison.Ordinal);
        if (from < 0 || to < from) throw new InvalidOperationException($"The page has no place for its {name}.");
        return page[..(from + start.Length)] + content + page[to..];
    }
}
