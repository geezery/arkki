using Arkki.Pdf;
using Arkki.Pdf.Layout;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Numbers in templates: what a placeholder's format gives, who says how numbers are written, and what is refused.</summary>
internal static class TemplateNumberTests
{
    public static void Run()
    {
        const string s = "\u00A0";
        Equal("a number", $"1{s}234,50", Say("{{n:number}}"));
        Equal("no decimals", $"1{s}235", Say("{{n:number 0}}"));
        Equal("the fewest and the most", $"1{s}234,5", Say("{{n:number 0-3}}"));
        Equal("money", $"1{s}234,50{s}€", Say("{{n:money}}"));
        Equal("money in whole units", $"1{s}235{s}€", Say("{{ n : money  0 }}"));
        Equal("percent", $"25,5{s}%", Say("{{p:percent}}"));
        Equal("percent with a fixed count", $"25,50{s}%", Say("{{p:percent 2}}"));
        Equal("a negative number", "−3,00", Say("{{neg:number}}"));
        Equal("zero is a number", "0,00", Say("{{zero:number}}"));
        Equal("null is nothing", "[]", Say("[{{none:money}}]"));
        Equal("without a format, as the JSON has it", "1234.50", Say("{{n}}"));
        Equal("without a format, from code", "1234.5", Say("{{n}}", data: new TemplateData().Set("n", 1234.5m)));
        Equal("no number from code", "", Say("{{n:number}}", data: new TemplateData().Set("n", (decimal?)null)));
        Equal("two in one text", $"1{s}234,50 / 25,5{s}%", Say("{{n:number}} / {{p:percent}}"));
        Equal("a number too large for an amount prints as it is", "1e99", Say("{{big}}", data: TemplateData.Parse("""{ "big": 1e99 }""")));

        // Who says how.
        Equal("English", "€1,234.50", Say("{{n:money}}", "\"en-GB\""));
        Equal("Norwegian", $"kr{s}1{s}234,50", Say("{{n:money}}", "\"nb\""));
        Equal("the language comes from the data", $"1.234,50{s}€", Say("{{n:money}}", "\"{{lang}}\""));
        Equal("one language with another currency", $"1{s}234,50{s}SEK", Say("{{n:money}}", """{ "language": "fi", "currency": "SEK" }"""));
        Equal("every sign of its own", "CHF" + s + "1'234.50 -3.00 25.5pc", Say("{{n:money}} {{neg:number}} {{p:percent}}",
            """{ "language": "de", "currency": "CHF", "currencyFirst": true, "groupSeparator": "'", "decimalSeparator": ".", "negativeSign": "-", "percentSign": "pc" }"""));
        Equal("the application's style", $"1.234,50{s}kr.", Say("{{n:money}}", null, NumberStyle.Danish));
        Equal("the template's own comes first", "€1,234.50", Say("{{n:money}}", "\"en\"", NumberStyle.Danish));
        Equal("a change to the application's style", $"1.234,50{s}DKK", Say("{{n:money}}", """{ "currency": "DKK" }""", NumberStyle.Danish));

        // Parts: a value that is one placeholder keeps its number.
        const string part = """{ "version": 1, "numbers": "fi", "parts": { "p": { "type": "text", "text": "{{v:number}}", "style": { "font": "sans" } } }, "content": { "type": "part", "name": "p", "with": { "v": "{{n}}" } } }""";
        Equal("a number goes through a part", $"1{s}234,50", TextOf(part, null, null));
        Fails("a text made of a number does not", part.Replace("{{n}}", "x{{n}}"), "text in the data");

        // The header is read for each page, and rows between pages with the last row's data.
        const string table = """
            { "version": 1, "numbers": "fi", "page": { "width": 200, "height": 150, "margins": 10 }, "styles": { "s": { "font": "sans", "size": 10 } },
              "header": { "type": "text", "text": "H{{n:number 0}}", "style": "s" },
              "content": { "type": "table", "textStyle": "s", "columns": [ { "width": "*", "align": "right", "decimal": "auto" } ],
                "rows": [ { "repeat": "rows", "item": { "cells": [ "{{sum:number}}" ] } } ], "carriedForward": { "cells": [ "C{{sum:money}}" ] } } }
            """;
        string all = TextOf(table, null, new TemplateData().Set("n", 7).Set("sum", 0).Set("rows", Enumerable.Range(1, 12).Select(i => new TemplateData().Set("sum", i * 1000m))));
        Check("in a header and between pages", all.Contains("H7") && System.Text.RegularExpressions.Regex.IsMatch(all, "C[1-9]\u00A0000,00\u00A0€"), all);

        // "auto" is the separator of the numbers.
        var (_, sans) = New();
        const string auto = """{ "version": 1, "numbers": "NUM", "content": { "type": "table", "columns": [ { "width": "*", "decimal": "auto" } ], "rows": [] } }""";
        foreach (var (language, expected) in (ReadOnlySpan<(string, char)>)[("fi", ','), ("en", '.')])
        {
            var bound = (Table)DocumentTemplate.Parse(auto.Replace("NUM", language)).Bind(new TemplateResources().AddFont("sans", sans), new TemplateData()).Content!;
            Equal("the column lines up on the separator of " + language, expected, bound.Columns[0].DecimalSeparator);
        }
        Fails("nothing to take \"auto\" from", auto.Replace("\"numbers\": \"NUM\", ", ""), "$.content.columns[0].decimal");

        // What is wrong is said at the check, before there is any data.
        Fails("no style", Text("{{n:money}}", null), "numbers");
        Fails("an unknown format", Text("{{n:euro}}", "\"fi\""), "number, money or percent");
        Fails("no format after the colon", Text("{{n:}}", "\"fi\""), "number, money or percent");
        Fails("too many decimals", Text("{{n:number 29}}", "\"fi\""), "format");
        Fails("the most below the fewest", Text("{{n:number 3-1}}", "\"fi\""), "format");
        Fails("money with a range", Text("{{n:money 0-2}}", "\"fi\""), "format");
        Fails("a pattern", Text("{{n:#,##0.00}}", "\"fi\""), "format");
        Fails("a page number", Text("{{page:number}}", "\"fi\""), "no format");
        Fails("an unknown language", Text("x", "\"xx\""), "fi, sv");
        Fails("no language and nothing to change", Text("x", """{ "currency": "SEK" }"""), "language");
        Fails("two decimal separators", Text("x", """{ "language": "fi", "decimalSeparator": ",," }"""), "$.numbers.decimalSeparator");
        Fails("a digit as a separator", Text("x", """{ "language": "fi", "decimalSeparator": "1" }"""), "$.numbers.decimalSeparator");
        Fails("a currency of a page", Text("x", $$"""{ "language": "fi", "currency": "{{new string('x', 99)}}" }"""), "$.numbers.currency");
        Fails("an unknown key", Text("x", """{ "language": "fi", "sign": "x" }"""), "sign");
        Fails("neither a text nor an object", Text("x", "1"), "$.numbers");
        Fails("a text where a number goes", Text("{{t:money}}", "\"fi\""), "without quotes");
        Fails("a list where a number goes", Text("{{list:money}}", "\"fi\""), "list");
        Fails("a language the data gets wrong", Text("x", "\"{{t}}\""), "'12,50'");
    }

    private static readonly string Json = """{ "n": 1234.50, "p": 25.5, "neg": -3, "zero": 0, "none": null, "t": "12,50", "lang": "de", "list": [] }""";

    private static string Text(string text, string? numbers) =>
        $$"""{ "version": 1, {{(numbers is null ? "" : $"\"numbers\": {numbers}, ")}}"content": { "type": "text", "text": "{{text}}", "style": { "font": "sans" } } }""";

    private static string Say(string text, string? numbers = "\"fi\"", NumberStyle? style = null, TemplateData? data = null)
    {
        var (_, sans) = New();
        TemplateResources resources = new TemplateResources { Numbers = style }.AddFont("sans", sans);
        DocumentTemplate template = DocumentTemplate.Parse(Text(text, numbers));
        template.Validate(resources);
        return ((TextBlock)template.Bind(resources, data ?? TemplateData.Parse(Json)).Content!).Text;
    }

    private static string TextOf(string json, NumberStyle? style, TemplateData? data)
    {
        var (doc, sans) = New();
        DocumentTemplate.Parse(json).Bind(new TemplateResources { Numbers = style }.AddFont("sans", sans), data ?? TemplateData.Parse(Json)).RenderTo(doc);
        var read = Arkki.Pdf.Reading.PdfReader.Open(doc.ToArray());
        return string.Join("\n", Enumerable.Range(0, read.PageCount).Select(i => read.ExtractText(i))).Trim();
    }

    private static void Fails(string name, string json, string says)
    {
        var (_, sans) = New();
        TemplateResources resources = new TemplateResources().AddFont("sans", sans);
        DocumentTemplate template = DocumentTemplate.Parse(json);
        string? message = null;
        try { template.Validate(resources); template.Bind(resources, TemplateData.Parse(Json)); }
        catch (InvalidDataException e) { message = e.Message; }
        Check("template numbers refused: " + name, message is not null && message.Contains(says, StringComparison.Ordinal), message ?? "accepted");
    }

    private static (PdfDocument, FontFamily) New()
    {
        var doc = new PdfDocument();
        return (doc, new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)));
    }
}
