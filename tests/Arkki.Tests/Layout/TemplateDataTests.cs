using System.Text;
using Arkki.Pdf.Layout;
using static Arkki.Tests.Assert;
using static Arkki.Tests.TemplateSamples;

namespace Arkki.Tests;

/// <summary>The data of a template read from JSON: what each kind of value becomes, and what is refused and where.</summary>
internal static class TemplateDataTests
{
    public static void Run()
    {
        TemplateData data = TemplateData.Parse("""
            { "text": "Äiti {{x}}", "number": 12.50, "yes": true, "no": false, "none": null, "empty": [],
              "a": { "b": { "c": "deep" }, "list": [ { "who": { "name": "Maija" }, "lines": [ { "n": 1 }, { "n": 2 } ] } ] } }
            """);
        Equal("a text", "Äiti {{x}}", Text(data, "text"));
        Equal("a number as it is written", "12.50", Text(data, "number"));
        Equal("true is a text", "true", Text(data, "yes"));
        Equal("false is empty", "", Text(data, "no"));
        Equal("null is empty", "", Text(data, "none"));
        Equal("an object inside an object: names with points", "deep", Text(data, "a.b.c"));
        Check("the object itself has no value", !data.TryGet("a", out _) && !data.TryGet("a.b", out _));
        Equal("an empty list", 0, List(data, "empty").Length);
        TemplateData item = List(data, "a.list").Single();
        Equal("the names of an item start from the item", "Maija", Text(item, "who.name"));
        Equal("a list in a list", "1,2", string.Join(",", List(item, "lines").Select(l => Text(l, "n"))));
        Equal("code can replace what was read", "new", Text(data.Set("text", "new"), "text"));
        Equal("a byte order mark is passed over", "x", Text(TemplateData.Parse([0xEF, 0xBB, 0xBF, .. "{\"a\":\"x\"}"u8]), "a"));

        byte[] code = Render(Invoice, InvoiceData());
        Check("the sample data is the same either way", code.AsSpan().SequenceEqual(Render(Invoice, TemplateData.Parse(InvoiceJson))));

        Bad("a list is not data", "[]", "$");
        Bad("a list of texts", """{ "a": { "b": [ {}, "x" ] } }""", "$.a.b[1]");
        Bad("a list in a list without an object", """{ "a": [ [] ] }""", "$.a[0]");
        Bad("a name with a space", """{ "a": [ { "first name": "x" } ] }""", "$.a[0].first name");
        Bad("an empty name", """{ "": "x" }""", "$.");
        Bad("the name of the page number", """{ "page": 1 }""", "$.page");
        Bad("the same name twice", """{ "a": "1", "a": "2" }""", "$.a");
        Bad("the same name in two ways", """{ "a.b": "1", "a": { "b": "2" } }""", "$.a.b");
        Bad("half a letter", """{ "a": "\ud800" }""", "Unicode");
        Bad("half a letter in a name", """{ "\ud800": "a" }""", "Unicode");
        Bad("not JSON", "{ \"a\": \n x }", "line 2");
        Bad("nothing", "", "JSON");
        Bad("nested without end", string.Concat(Enumerable.Repeat("{\"a\":", 5000)), "JSON");
        Throws<ArgumentNullException>("null", () => TemplateData.Parse((string)null!));
    }

    /// <summary><see cref="InvoiceData"/> as JSON.</summary>
    private const string InvoiceJson = """
        { "seller": "Konepaja Oy", "number": 1187, "reference": "PO-7", "currency": "EUR", "discount": null, "total": "516,00",
          "lines": [ { "name": "Machining 1", "qty": 2, "amount": "258,00" }, { "name": "Machining 2", "qty": 2, "amount": "258,00" } ],
          "notes": [ { "text": "Payment in 14 days" }, { "text": "Penalty interest 8 %" } ] }
        """;

    private static string Text(TemplateData data, string name) => data.TryGet(name, out object value) ? value as string ?? ((TemplateNumber)value).Text : "(absent)";

    private static TemplateData[] List(TemplateData data, string name) => data.TryGet(name, out object value) ? (TemplateData[])value : [];

    private static void Bad(string name, string json, string where)
    {
        try
        {
            TemplateData.Parse(json);
            Check($"data refused: {name}", false, "it was taken");
        }
        catch (InvalidDataException e)
        {
            Check($"data refused: {name}", e.Message.Contains(where), e.Message);
        }
    }
}
