using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using Arkki.Pdf;
using Arkki.Pdf.Layout;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// Templates against broken and hostile input. A tenant writes a template, so it is read like a file from a
/// stranger: mutated bytes, mutated JSON values and hand-made traps must each end, in time, with a document
/// or with <see cref="InvalidDataException"/> or <see cref="NotSupportedException"/>.
/// </summary>
internal static class TemplateFuzzTests
{
    public static void Run()
    {
        int iterations = int.TryParse(Environment.GetEnvironmentVariable("ARKKI_FUZZ_ITERATIONS"), out int n) ? n : 150;
        int fuzzSeed = int.TryParse(Environment.GetEnvironmentVariable("ARKKI_FUZZ_SEED"), out int sd) ? sd : 20261220;
        var rng = new Random(fuzzSeed);
        string[] seeds = [TemplateSamples.Invoice, Everything(), NewKeys, Fields];
        var failures = new List<string>();
        var watch = Stopwatch.StartNew();
        int cases = 0, rendered = 0;
        foreach (string seed in seeds)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(seed);
            for (int i = 0; i < iterations * 3; i++)
            {
                // Mutated bytes are mostly broken JSON, wrong values are good JSON that says the wrong thing, and
                // changed values are mostly a good template that asks for a strange layout.
                byte[] mutated = (i % 3) switch { 0 => MutateBytes(bytes, rng), 1 => MutateValues(seed, rng, wrong: true), _ => MutateValues(seed, rng, wrong: false) };
                cases++;
                string? problem = Exercise(mutated, ref rendered);
                if (problem is not null && failures.Count < 10) failures.Add(problem);
            }
        }
        Check($"template fuzz: {cases} mutated templates end in a document or a documented exception", failures.Count == 0, string.Join("\n", failures));
        // If nearly every mutation were refused, the fuzz would only be testing the first check it meets.
        Check("template fuzz: a fair share of the mutations still render", rendered > cases / 10, $"{rendered} of {cases}");
        Console.WriteLine($"      template fuzz: {cases} cases, {rendered} rendered, in {watch.Elapsed.TotalSeconds:0.0} s");

        foreach (var (name, json) in Traps())
        {
            int ignored = 0;
            string? problem = Exercise(Encoding.UTF8.GetBytes(json), ref ignored);
            Check($"template trap: {name}", problem is null, problem);
        }
    }

    /// <summary>A template with every element, written from a tree, so that the fuzz reaches every reader.</summary>
    private static string Everything()
    {
        var document = new PdfDocument();
        var sans = new FontFamily(document.AddFont(TestData.Regular), document.AddFont(TestData.Bold));
        var body = new TextStyle(sans, 9);
        var table = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Mm(30), HAlign.Right)]) { RowRule = Color.Gray(0.8) };
        table.SetHeader(new RowStyle(Background: Color.Gray(0.9)), new TextBlock("Item", body), new TextBlock("Amount", body));
        table.AddRow(new RowStyle(RuleAbove: Color.Black, KeepWithNext: 1), new TextBlock("{{name}}", body).SpanColumns(2).CellFill(Color.White, Color.Black));
        table.AddRow(body, "a", "b");
        var flow = new FlowDocument
        {
            Content = new Column(
                new TextBlock([new TextSpan("Due ", body), new TextSpan("{{due}}", body with { Bold = true, Ink = Color.Gray(0.35) })], HAlign.Justify) { SpaceAfter = 4 },
                new TextBlock([new TextSpan("office\t{{name}}", body with { Underline = true, Kerning = true, Ligatures = true, Position = TextPosition.Superscript }) { Link = new Uri("https://example.com/{{name}}") }])
                    { TabStops = [new TabStop(200, TabAlign.Right, ".")], MinLinesAtBreak = 2 },
                new Box(new Spacer(10)) { Background = Color.Gray(0.9), CornerRadius = 4 },
                new BarcodeBox(new Arkki.Pdf.Barcodes.DataMatrix { Gs1 = true }, "(01)06401234567891", 40, 40),
                new BarcodeBox(new Arkki.Pdf.Barcodes.Pdf417 { Columns = 4 }, "{{name}}", 150, 40),
                new BarcodeBox(new Arkki.Pdf.Barcodes.Itf14(), "0640123456789", 150, 40),
                new Row { Spacing = 4 }.Add(Len.Star(), new TextBlock("left", body).Padding(4).Border(Color.Black)).Add(Len.Pt(80), new ImageBox(TemplateSamples.Logo, 80, 30)),
                new Rule(Color.Black), new Spacer(10), new TextBlock("Heading", body).KeepWithNext(), table.KeepTogether(),
                new ListBlock(body, ListMarker.LowerLetter).Add("one").Add(new ListBlock(body).Add("nested")),
                new PageBreak(),
                new BarcodeBox(new Arkki.Pdf.Barcodes.QrCode(), "{{name}}", 60, 60),
                new BarcodeBox(new Arkki.Pdf.Barcodes.Ean13(), "640123456789", 100, 40)) { Spacing = 6 },
        };
        return DocumentTemplate.From(flow, new TextBlock("{{name}}", body), new TextBlock("{{page}} / {{pages}}", body), TemplateSamples.Resources(sans)).ToJson();
    }

    /// <summary>The keys added since 1.2: themes with fonts, parts with values, automatic, limited and decimal columns, stripes, groups, fits and crops; and those of 1.3: spaces, least heights and what a screen reader is told.</summary>
    private const string NewKeys = """
        { "version": 1,
          "theme": { "colors": { "brand": "#19416e", "zebra": [0.95, 0.95, 0.95] }, "sizes": { "h": 14, "gap": "3mm", "m": "15mm" }, "fonts": { "head": "sans" } },
          "page": { "size": "A4", "margins": "@m" },
          "styles": { "body": { "font": "sans", "size": 9 }, "title": { "font": "@head", "size": "@h", "ink": "@brand", "bold": true } },
          "parts": {
            "address": { "type": "column", "children": [ { "type": "text", "text": "{{who}}", "style": "title" }, { "type": "part", "name": "line" } ] },
            "line": { "type": "rule", "color": "@brand", "thickness": 0.5 } },
          "header": { "type": "part", "name": "address", "with": { "who": "{{seller}}" } },
          "content": { "type": "column", "spacing": "@gap", "children": [
            { "type": "image", "image": "logo", "maxWidth": "40mm", "maxHeight": "15mm", "fit": "cover", "crop": [0.1, 0, 0.1, 0.2], "alt": "Logo of {{seller}}" },
            { "type": "image", "image": "logo", "maxWidth": "40mm", "maxHeight": "40mm", "fit": "cover", "aspectRatio": 1.5, "anchor": ["center", "top"], "decorative": true },
            { "type": "row", "cells": [ { "width": "auto", "minWidth": 20, "maxWidth": 120, "content": { "type": "part", "name": "address", "with": { "who": "{{number}}" } } },
                                        { "width": "*", "minWidth": 50, "content": { "type": "spacer", "height": 4 } } ] },
            { "type": "box", "minHeight": 60, "verticalAlign": "bottom", "spaceBefore": 9, "child": { "type": "text", "text": "OSTO     {{total}}  EUR", "style": "body", "keepSpaces": true, "align": "justify" } },
            { "type": "rule", "spaceBefore": "@gap", "spaceAfter": 3 },
            { "type": "text", "text": "{{name}}", "style": "title", "heading": 2, "language": "fi", "link": "https://example.com/", "linkDescription": "About {{seller}}" },
            { "type": "table", "textStyle": "body", "stripes": { "second": "@zebra" },
              "columns": [ { "width": "auto", "maxWidth": 200, "rowHeader": true }, { "width": "*", "minWidth": 40 }, { "width": "30mm", "align": "right", "decimal": "," } ],
              "header": { "cells": [ "Item", "Qty", "Amount" ] },
              "rows": [
                { "group": { "header": { "cells": [ "{{seller}}" ] }, "continued": { "cells": [ "{{seller}} (continued)" ] },
                  "rows": [ { "repeat": "lines", "item": { "cells": [ "{{name}}", "{{qty}}", "{{amount}}" ] } } ],
                  "footer": { "style": { "ruleAbove": "@brand" }, "cells": [ "Subtotal", "", "{{total}}" ] } } },
                { "cells": [ "Total", "", "{{total}}" ] } ] } ] } }
        """;

    /// <summary>Form fields of every kind, some made from the data, and numbers with formats.</summary>
    private const string Fields = """
        { "version": 1, "numbers": { "language": "fi", "currency": "SEK", "groupSeparator": ".", "decimalSeparator": ",", "currencyFirst": true },
          "styles": { "body": { "font": "sans", "size": 9 } },
          "content": { "type": "column", "spacing": 4, "children": [
            { "type": "text", "text": "{{sum:money}} {{sum:number 0-3}} {{sum:percent 1}}", "style": "body" },
            { "type": "textField", "name": "a.b", "value": "{{name}}", "lines": 3, "maxLength": 50, "fontSize": 9, "height": 40, "label": "Name", "labelStyle": "body", "labelGap": 2 },
            { "type": "row", "cells": [ { "width": "*", "content": { "type": "checkBox", "name": "a.c", "checked": "{{name}}", "size": 10, "align": "right", "description": "{{name}}" } },
                                        { "width": "20mm", "content": { "type": "signatureField", "name": "sign", "height": 30, "background": "#eeeeee" } } ] },
            { "type": "radioButton", "name": "way", "value": "x", "selected": "{{name}}", "label": { "type": "text", "text": "X", "style": "body" } },
            { "type": "radioButton", "name": "way", "value": "y", "selected": true, "readOnly": true },
            { "type": "comboBox", "name": "city", "options": [ "Turku", "{{name}}" ], "value": "{{name}}", "editable": true },
            { "type": "listBox", "name": "days", "options": [ "Mon", "Tue" ], "values": [ "Mon", "Tue" ], "multiSelect": true, "height": 30, "fontSize": 0 },
            { "type": "table", "textStyle": "body", "columns": [ { "width": "*", "decimal": "auto" }, { "width": "*" } ],
              "rows": [ { "repeat": "lines", "item": { "cells": [ "{{sum:number}}", { "when": "name", "type": "textField", "name": "line.{{name}}" } ] } } ] } ] } }
        """;

    private static readonly TemplateData Data = TemplateSamples.InvoiceData().Set("name", "Arkki").Set("due", "7.12.2026").Set("sum", -1234.565m);

    /// <summary>Parses, checks, binds and renders; null when it ended acceptably.</summary>
    private static string? Exercise(byte[] json, ref int rendered)
    {
        bool done = false;
        var task = Task.Run(() =>
        {
            DocumentTemplate template = DocumentTemplate.Parse(json);
            var document = new PdfDocument();
            TemplateResources resources = TemplateSamples.Resources(new FontFamily(document.AddFont(TestData.Regular), document.AddFont(TestData.Bold)));
            // Bound first: a check reads more of the template, and would hide what only a binding reaches.
            FlowDocument? flow = null;
            Exception? refused = null;
            try { flow = template.Bind(resources, Data); }
            catch (Exception e) when (e is InvalidDataException or NotSupportedException) { refused = e; }
            template.ToUtf8Json();
            if (flow is null)
            {
                try { template.Validate(resources); }
                catch (Exception e) when (e is InvalidDataException or NotSupportedException) { }
                throw refused!;
            }
            try
            {
                flow.Diagnose().ToString();
                flow.RenderTo(document);
            }
            catch (InvalidOperationException e) when (e.Message.StartsWith("Content does not fit", StringComparison.Ordinal))
            {
                // FlowDocument's own answer to an element taller than the page, the same as for a tree built in code.
                return;
            }
            document.ToArray();
            done = true;
        });
        try
        {
            if (!task.Wait(TimeSpan.FromSeconds(20))) return $"hang: no result in 20 s ({Describe(json)})";
            if (done) rendered++;
            return null;
        }
        catch (AggregateException e)
        {
            Exception inner = e.InnerException!;
            if (inner is InvalidDataException or NotSupportedException) return null;
            return $"{inner.GetType().Name}: {inner.Message} ({Describe(json)})\n{inner.StackTrace?.Split('\n').Where(l => l.Contains("Arkki.Pdf")).Take(3).Aggregate("", (a, l) => a + l.Trim() + "\n")}";
        }
    }

    private static string Describe(byte[] data)
    {
        string path = Path.Combine(Path.GetTempPath(), $"arkki-template-fuzz-{Guid.NewGuid():N}.json");
        File.WriteAllBytes(path, data);
        return path;
    }

    private static byte[] MutateBytes(byte[] seed, Random rng)
    {
        var d = new List<byte>(seed);
        int edits = rng.Next(1, 4);
        for (int e = 0; e < edits && d.Count > 0; e++)
        {
            int at = rng.Next(d.Count);
            switch (rng.Next(6))
            {
                case 0: d[at] = (byte)rng.Next(256); break;                                   // any byte, also broken UTF-8
                case 1: d.RemoveRange(at, Math.Min(rng.Next(1, 32), d.Count - at)); break;    // cut a run
                case 2: d.RemoveRange(at, d.Count - at); break;                               // truncate
                case 3: { int from = rng.Next(d.Count); d.InsertRange(at, d.GetRange(from, Math.Min(32, d.Count - from))); break; } // duplicate
                case 4: d[at] = (byte)"0123456789-.e"[rng.Next(13)]; break;                   // a piece of a number
                case 5: d[at] = (byte)"{}[]\":,\\ "[rng.Next(9)]; break;                      // a piece of the syntax
            }
        }
        return [.. d];
    }

    private static readonly string[] Wrong =
    [
        "null", "true", "-1", "0", "1", "3.5", "1e9", "1e308", "1e999", "99999999999999999999", "\"\"", "\"x\"", "\"{{\"", "\"{{name}}\"", "\"{{lines}}\"",
        "\"{{page}}\"", "\"{{nothing}}\"", "\"{{sum:money}}\"", "\"{{name:number}}\"", "\"{{sum:number 9999999999}}\"", "\"*\"", "\"0*\"", "\"1e5*\"", "\"99999999mm\"", "\"0.001pt\"", "\"#zzzzzz\"", "\"#000000\"", "[]", "{}", "[1, 2, 3]",
        "\"body\"", "\"sans\"", "\"logo\"", "\"lines\"", "\"text\"", "\"table\"", "\"column\"", "\"qr\"", "{\"type\": \"pageBreak\"}",
        "{\"type\": \"spacer\", \"height\": 100000}", "{\"type\": \"text\", \"text\": \"{{name}}\", \"style\": \"body\"}",
        "{\"repeat\": \"lines\", \"item\": {\"type\": \"text\", \"text\": \"{{name}}\", \"style\": \"body\"}}", "{\"font\": \"sans\", \"size\": 0.0001, \"lineHeight\": 0.0001}",
    ];

    private static readonly string[] Keys =
        ["type", "when", "name", "value", "label", "options", "numbers", "repeat", "item", "text", "style", "child", "children", "cells", "rows", "columns", "content", "width", "height", "size", "version", "x"];

    private static readonly double[] Numbers = [0, 0.001, 0.5, 1, 7, 50, 300, 842, 5000, 99999];

    private static readonly string[] Texts =
        ["", " ", "{{name}}", "{{ due }} {{name}}", "{{sum:number 0-28}}", "\n\n\n", "word word word word word word word word word word word word word word", "Wwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwwww", "é\u00ad\u200b\ud83d\ude00"];

    /// <summary>
    /// Changes one to three places of the JSON, keeping it JSON. With <paramref name="wrong"/> the changes
    /// break the format; without it a number becomes another number and a text another text of its kind.
    /// </summary>
    private static byte[] MutateValues(string seed, Random rng, bool wrong)
    {
        JsonNode root = JsonNode.Parse(seed)!;
        for (int edits = rng.Next(1, 4); edits > 0 && !wrong; edits--)
        {
            var values = new List<JsonValue>();
            CollectValues(root, values);
            JsonValue target = values[rng.Next(values.Count)];
            JsonNode replacement;
            if (target.GetValueKind() == System.Text.Json.JsonValueKind.Number) replacement = JsonValue.Create(Numbers[rng.Next(Numbers.Length)]);
            else if (target.GetValueKind() != System.Text.Json.JsonValueKind.String) continue;
            else
            {
                string old = target.GetValue<string>();
                // A width, a colour or a text with spaces or placeholders can take another; a name or a keyword cannot.
                if (old.EndsWith('*') || old.EndsWith("mm", StringComparison.Ordinal)) replacement = JsonValue.Create(rng.Next(3) switch { 0 => "*", 1 => "0.01*", _ => rng.Next(400) + "mm" });
                else if (old.StartsWith('#')) replacement = JsonValue.Create("#" + rng.Next(0x1000000).ToString("x6"));
                else if (target.Parent is JsonObject && target.GetPropertyName() == "text" || target.Parent is JsonArray) replacement = JsonValue.Create(Texts[rng.Next(Texts.Length)]);
                else continue;
            }
            target.ReplaceWith(replacement);
        }
        for (int edits = rng.Next(1, 4); edits > 0 && wrong; edits--)
        {
            // Every object and array in the tree, with the root: one of them is changed.
            var containers = new List<JsonNode>();
            Collect(root, containers);
            JsonNode target = containers[rng.Next(containers.Count)];
            JsonNode? value = JsonNode.Parse(Wrong[rng.Next(Wrong.Length)]);
            if (target is JsonObject o)
            {
                var names = o.Select(p => p.Key).ToList();
                string name = names.Count > 0 ? names[rng.Next(names.Count)] : "x";
                switch (rng.Next(5))
                {
                    case 0: o[name] = value; break;                                              // a wrong value
                    case 1: o.Remove(name); break;                                               // a missing key
                    case 2: o[Keys[rng.Next(Keys.Length)]] = value; break;                       // a key that does not belong
                    case 3: { JsonNode? old = o[name]; o.Remove(name); o[Keys[rng.Next(Keys.Length)]] = old; break; } // a renamed key
                    case 4: o[name] = o.DeepClone(); break;                                      // the object inside itself
                }
            }
            else if (target is JsonArray a)
            {
                switch (rng.Next(4))
                {
                    case 0: a.Add(value); break;
                    case 1: if (a.Count > 0) a.RemoveAt(rng.Next(a.Count)); break;
                    case 2: if (a.Count > 0) a[rng.Next(a.Count)] = value; break;
                    case 3: if (a.Count > 0) for (int i = 0; i < 40; i++) a.Add(a[0]!.DeepClone()); break;   // many of the same
                }
            }
        }
        return Encoding.UTF8.GetBytes(root.ToJsonString());
    }

    private static void CollectValues(JsonNode node, List<JsonValue> into)
    {
        if (node is JsonValue v) into.Add(v);
        else if (node is JsonObject o) { foreach (var p in o) if (p.Value is not null) CollectValues(p.Value, into); }
        else if (node is JsonArray a) { foreach (JsonNode? item in a) if (item is not null) CollectValues(item, into); }
    }

    private static void Collect(JsonNode node, List<JsonNode> into)
    {
        if (node is JsonObject o)
        {
            into.Add(o);
            foreach (var p in o) if (p.Value is not null) Collect(p.Value, into);
        }
        else if (node is JsonArray a)
        {
            into.Add(a);
            foreach (JsonNode? item in a) if (item is not null) Collect(item, into);
        }
    }

    private static IEnumerable<(string, string)> Traps()
    {
        const string styles = "\"styles\": {\"body\": {\"font\": \"sans\", \"size\": 9}}";
        static string Doc(string content, string extra = "") => "{\"version\": 1, " + extra + styles + ", \"content\": " + content + "}";
        const string text = "{\"type\": \"text\", \"text\": \"{{name}}\", \"style\": \"body\"}";
        static string Repeat(string of, string item) => "{\"type\": \"column\", \"children\": [{\"repeat\": \"" + of + "\", \"item\": " + item + "}]}";

        yield return ("empty", "");
        yield return ("a number", "1");
        yield return ("an array", "[]");
        yield return ("an empty object", "{}");
        yield return ("arrays nested 100 000 deep", new string('[', 100_000));
        yield return ("objects nested 100 000 deep", string.Concat(Enumerable.Repeat("{\"a\":", 100_000)));
        yield return ("boxes nested 200 deep", Doc(string.Concat(Enumerable.Repeat("{\"type\": \"box\", \"child\": ", 200)) + text + new string('}', 200)));
        yield return ("columns nested 200 deep", Doc(string.Concat(Enumerable.Repeat("{\"type\": \"column\", \"children\": [", 200)) + text + string.Concat(Enumerable.Repeat("]}", 200))));
        yield return ("repeats nested in repeats", Doc(Repeat("lines", Repeat("lines", Repeat("lines", Repeat("notes", Repeat("lines", text)))))));
        yield return ("a repeat as the item of a repeat, 300 deep",
            Doc("{\"type\": \"column\", \"children\": [" + string.Concat(Enumerable.Repeat("{\"repeat\": \"lines\", \"item\": ", 300)) + text + new string('}', 300) + "]}"));
        yield return ("a hundred thousand children", Doc("{\"type\": \"column\", \"children\": [" + string.Join(",", Enumerable.Repeat(text, 100_000)) + "]}"));
        yield return ("twenty thousand page breaks", Doc("{\"type\": \"column\", \"children\": [" + string.Join(",", Enumerable.Repeat("{\"type\": \"pageBreak\"}", 20_000)) + "]}"));
        yield return ("a megabyte of one key", Doc("{\"type\": \"text\", \"" + new string('k', 1_000_000) + "\": 1}"));
        yield return ("a megabyte of one style name", Doc("{\"type\": \"text\", \"text\": \"x\", \"style\": \"" + new string('s', 1_000_000) + "\"}"));
        yield return ("a megabyte of placeholders", Doc("{\"type\": \"text\", \"text\": \"" + string.Concat(Enumerable.Repeat("{{name}}", 125_000)) + "\", \"style\": \"body\"}"));
        yield return ("a megabyte of open braces", Doc("{\"type\": \"text\", \"text\": \"" + new string('{', 1_000_000) + "\", \"style\": \"body\"}"));
        yield return ("ten thousand styles in a chain", "{\"version\": 1, \"styles\": {\"s0\": {\"font\": \"sans\"}, "
            + string.Join(",", Enumerable.Range(1, 10_000).Select(i => $"\"s{i}\": {{\"base\": \"s{i - 1}\"}}")) + "}, \"content\": {\"type\": \"text\", \"text\": \"x\", \"style\": \"s10000\"}}");
        yield return ("a table of a thousand columns", Doc("{\"type\": \"table\", \"textStyle\": \"body\", \"columns\": ["
            + string.Join(",", Enumerable.Repeat("{\"width\": \"*\"}", 1000)) + "], \"rows\": [{\"cells\": [" + string.Join(",", Enumerable.Repeat("\"x\"", 1000)) + "]}]}"));
        yield return ("a span of a thousand columns in a table of one", Doc("{\"type\": \"table\", \"columns\": [{\"width\": \"*\"}], \"rows\": [{\"cells\": [{\"type\": \"columnSpan\", \"columns\": 1000, \"content\": " + text + "}]}]}"));
        yield return ("a tiny font and line height", Doc("{\"type\": \"text\", \"text\": \"" + string.Concat(Enumerable.Repeat("word ", 2000)) + "\", \"style\": {\"font\": \"sans\", \"size\": 0.0001, \"lineHeight\": 0.0001}}"));
        yield return ("a huge font", Doc("{\"type\": \"text\", \"text\": \"x\", \"style\": {\"font\": \"sans\", \"size\": 10000, \"lineHeight\": 100}}"));
        yield return ("an image taller than the page", Doc("{\"type\": \"image\", \"image\": \"logo\", \"maxWidth\": 100000, \"maxHeight\": 100000}"));
        yield return ("a keep-together taller than the page", Doc("{\"type\": \"keepTogether\", \"child\": {\"type\": \"column\", \"children\": [" + string.Join(",", Enumerable.Repeat(text, 500)) + "]}}"));
        yield return ("a header taller than the page", Doc(text, "\"header\": {\"type\": \"box\", \"top\": 5000, \"child\": " + text + "}, "));
        yield return ("a reserve that leaves a point", Doc(text, "\"page\": {\"lastPageReserve\": 740}, "));
        yield return ("a page a point wide", Doc(text, "\"page\": {\"width\": 1, \"height\": 1, \"margins\": 0}, "));
        yield return ("a row of zero-width cells", Doc("{\"type\": \"row\", \"cells\": [{\"width\": 0, \"content\": " + text + "}, {\"width\": \"0.0001*\", \"content\": " + text + "}]}"));
        yield return ("a list that starts far below one", Doc("{\"type\": \"list\", \"style\": \"body\", \"marker\": \"lowerLetter\", \"start\": -1000000, \"items\": [\"a\", \"b\"]}"));
        yield return ("a QR code of eight thousand letters", Doc("{\"type\": \"barcode\", \"symbology\": \"qr\", \"errorCorrection\": \"H\", \"text\": \"" + new string('a', 8000) + "\", \"width\": 50, \"height\": 50}"));
        yield return ("a Code 128 of eight thousand letters, a point wide", Doc("{\"type\": \"barcode\", \"symbology\": \"code128\", \"text\": \"" + new string('a', 8000) + "\", \"width\": 1, \"height\": 1}"));
        yield return ("a barcode of control characters", Doc("{\"type\": \"barcode\", \"symbology\": \"code128\", \"text\": \"\\u0000\\u0001\\uffff\", \"width\": 50, \"height\": 20}"));
        yield return ("text of control characters and lone marks", Doc("{\"type\": \"text\", \"text\": \"\\u0000\\u0007\\u00ad\\u00ad\\u0301\\ufffe\\n\\n\\t\", \"style\": \"body\"}"));
    }
}
