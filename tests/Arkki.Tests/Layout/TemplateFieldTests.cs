using Arkki.Pdf;
using Arkki.Pdf.Layout;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Form fields in templates: every key, fields made from the data, what is refused at binding, and the way back from code.</summary>
internal static class TemplateFieldTests
{
    private const string Form = """
        { "version": 1, "styles": { "s": { "font": "sans", "size": 9 } }, "content": { "type": "column", "spacing": 5, "children": [
          { "type": "textField", "name": "who", "value": "{{name}}", "maxLength": 40, "label": "Name", "labelStyle": "s", "labelGap": 4, "background": "#eeeeee", "readOnly": true },
          { "type": "textField", "name": "notes", "lines": 4, "fontSize": 8, "description": "Your notes", "spaceBefore": 12 },
          { "type": "textField", "name": "high", "height": "20mm", "label": { "type": "text", "spans": [ { "text": "A " }, { "text": "high one" } ], "style": "s" } },
          { "type": "checkBox", "name": "yes", "checked": "{{paid}}", "size": 14, "align": "right", "label": "Paid", "labelStyle": "s" },
          { "type": "checkBox", "name": "no", "checked": "{{unpaid}}" },
          { "type": "checkBox", "name": "always", "checked": true },
          { "repeat": "ways", "item": { "type": "radioButton", "name": "delivery", "value": "{{id}}", "selected": "{{way}}", "description": "Delivery", "label": "{{text}}", "labelStyle": "s" } },
          { "type": "comboBox", "name": "city", "options": [ "Turku", { "repeat": "cities", "item": "{{city}}" } ], "value": "{{home}}" },
          { "type": "comboBox", "name": "other", "options": [], "value": "Own", "editable": true, "height": 30 },
          { "type": "listBox", "name": "days", "options": [ "Mon", "Tue", "Wed" ], "multiSelect": true, "values": [ "Mon", { "repeat": "chosen", "item": "{{day}}" } ] },
          { "type": "signatureField", "name": "sign.here", "height": 30 },
          { "repeat": "ways", "item": { "type": "textField", "name": "line.{{id}}.count", "value": "{{count:number 0}}" } } ] } }
        """;

    private const string FormData = """
        { "name": "Maija", "paid": true, "unpaid": false, "way": "post", "home": "Oulu",
          "ways": [ { "id": "pickup", "text": "Pick up", "count": 1200 }, { "id": "post", "text": "By post", "count": 3 } ],
          "cities": [ { "city": "Oulu" }, { "city": "Vaasa" } ], "chosen": [ { "day": "Wed" }, { "day": null } ] }
        """;

    public static void Run()
    {
        Every();
        Refused();
        FromCode();
        Limits();
    }

    private static void Every()
    {
        var (doc, sans) = New();
        DocumentTemplate template = DocumentTemplate.Parse(Form);
        TemplateResources resources = Resources(sans);
        template.Validate(resources);
        template.Bind(resources, TemplateData.Parse(FormData)).RenderTo(doc);
        PdfForm form = PdfDocument.Open(doc.ToArray()).Form;
        Equal("the fields in order", "who,notes,high,yes,no,always,delivery,city,other,days,sign.here,line.pickup.count,line.post.count", string.Join(",", form.Fields.Select(f => f.Name)));
        Equal("a value from the data", "Maija", form["who"].Value);
        Check("a locked field", form["who"].ReadOnly && !form["notes"].ReadOnly);
        Equal("the label describes the field", "Name", form["who"].Description);
        Equal("or the description does", "Your notes", form["notes"].Description);
        Equal("a label of several spans", "A high one", form["high"].Description);
        Check("several lines", form["notes"].Multiline && !form["who"].Multiline);
        Check("true checks a box, false does not", form["yes"].IsChecked && !form["no"].IsChecked && form["always"].IsChecked);
        Equal("the button with the data's value is chosen", "post", form["delivery"].Value);
        Equal("a button for each item", "pickup,post", string.Join(",", form["delivery"].Options.Order()));
        Equal("options from the template and the data", "Turku,Oulu,Vaasa", string.Join(",", form["city"].Options));
        Equal("the chosen option", "Oulu", form["city"].Value);
        Equal("an editable list takes any value", "Own", form["other"].Value);
        Equal("several values, and an empty one chooses nothing", "Mon,Wed", string.Join(",", form["days"].Selected!));
        Equal("a signature field", PdfFieldKind.Signature, form["sign.here"].Kind);
        Equal("a formatted number in a field", "1.200", form["line.pickup.count"].Value);

        // The same document as code builds, to the byte.
        const string one = """{ "version": 1, "content": { "type": "listBox", "name": "a", "options": [ "x", "y" ], "values": [ "y" ], "fontSize": 12 } }""";
        var (inCode, _) = New();
        new FlowDocument { Content = new ListBoxField("a", ["x", "y"]) { Values = ["y"], FontSize = 12 } }.RenderTo(inCode);
        Check("the same bytes as in code", inCode.ToArray().AsSpan().SequenceEqual(Render(one)));
    }

    private static void Refused()
    {
        Bad("no name", """{ "type": "textField" }""", "$.content", "name");
        Bad("an empty name", """{ "type": "textField", "name": "" }""", "$.content.name", "empty");
        Bad("a dot at the end", """{ "type": "textField", "name": "a." }""", "$.content.name", "a.");
        Bad("a name of thousands of letters", $$"""{ "type": "textField", "name": "{{new string('a', 300)}}" }""", "$.content.name", "256");
        Bad("an unknown key", """{ "type": "checkBox", "name": "a", "lines": 2 }""", "$.content", "lines");
        Bad("no height", """{ "type": "signatureField", "name": "a", "height": 0 }""", "$.content", "positive");
        Bad("a label with no style", """{ "type": "textField", "name": "a", "label": "x" }""", "$.content.label", "labelStyle");
        Bad("a style with no label", """{ "type": "textField", "name": "a", "labelStyle": "s" }""", "$.content.labelStyle", "label");
        Bad("a heading as a label", """{ "type": "textField", "name": "a", "label": { "type": "text", "text": "x", "style": "s", "heading": 1 } }""", "$.content.label", "heading");
        Bad("a label that is not a text", """{ "type": "textField", "name": "a", "label": { "type": "rule" } }""", "$.content.label", "text");
        Bad("a radio value with a space", """{ "type": "radioButton", "name": "a", "value": "by post" }""", "$.content.value", "ASCII");
        Bad("the value that means none", """{ "type": "radioButton", "name": "a", "value": "Off" }""", "$.content.value", "Off");
        Bad("a value that is no option", """{ "type": "comboBox", "name": "a", "options": [ "x" ], "value": "y" }""", "$.content.value", "'y'");
        Bad("one of several values is no option", """{ "type": "listBox", "name": "a", "options": [ "x" ], "multiSelect": true, "values": [ "x", "y" ] }""", "$.content.values[1]", "'y'");
        Bad("several values in a list that takes one", """{ "type": "listBox", "name": "a", "options": [ "x", "y" ], "values": [ "x", "y" ] }""", "$.content.values[1]", "multiSelect");
        Bad("an option twice", """{ "type": "comboBox", "name": "a", "options": [ "x", "x" ] }""", "$.content.options[1]", "already");

        // Names that clash are known only with the data: a check cannot say which of two fields will be there.
        static string Two(string a, string b) => $$"""{ "type": "column", "children": [ { {{a}} }, { {{b}} } ] }""";
        Bad("the same name twice", Two("\"type\": \"textField\", \"name\": \"a\"", "\"type\": \"checkBox\", \"name\": \"a\""), "$.content.children[1].name", "already", check: false);
        Bad("a field and a part of its name", Two("\"type\": \"textField\", \"name\": \"a.b\"", "\"type\": \"textField\", \"name\": \"a\""), "$.content.children[1].name", "a.…", check: false);
        Bad("the other way round", Two("\"type\": \"textField\", \"name\": \"a\"", "\"type\": \"textField\", \"name\": \"a.b.c\""), "$.content.children[1].name", "'a'", check: false);
        Bad("a radio value twice", Two("\"type\": \"radioButton\", \"name\": \"a\", \"value\": \"x\"", "\"type\": \"radioButton\", \"name\": \"a\", \"value\": \"x\""), "$.content.children[1].name", "'x'", check: false);
        Bad("a group and a field", Two("\"type\": \"textField\", \"name\": \"a\"", "\"type\": \"radioButton\", \"name\": \"a\", \"value\": \"x\""), "$.content.children[1].name", "already", check: false);
        Bad("one name for every item", """{ "type": "column", "children": [ { "repeat": "two", "item": { "type": "textField", "name": "a" } } ] }""", "$.content.children[0].item.name", "repeat", check: false);
        Check("one of two, by the data", Fails(Two("\"type\": \"textField\", \"name\": \"a\", \"when\": \"name\"", "\"type\": \"textField\", \"name\": \"a\", \"when\": \"missing\""), check: false) is null);

        // What every page draws again.
        const string field = """{ "type": "textField", "name": "a" }""";
        static string Table(string rows) => $$"""{ "type": "table", "textStyle": "s", "columns": [ { "width": "*" } ], {{rows}} }""";
        Bad("in the header row", Table($$""" "header": { "cells": [ {{field}} ] }, "rows": [] """), "$.content.header.cells[0].name", "every page");
        Bad("in a carried-forward row", Table($$""" "rows": [ { "cells": [ "x" ] } ], "carriedForward": { "cells": [ {{field}} ] } """), "$.content.carriedForward.cells[0].name", "every page");
        Bad("in a group's header", Table($$""" "rows": [ { "group": { "header": { "cells": [ {{field}} ] }, "rows": [] } } ] """), "header.cells[0].name", "continued");
        Bad("in a continued row", Table($$""" "rows": [ { "group": { "header": { "cells": [ "x" ] }, "continued": { "cells": [ {{field}} ] }, "rows": [] } } ] """), "continued.cells[0].name", "every page");
        Check("in a group's header that is drawn once", Fails(Table($$""" "rows": [ { "group": { "header": { "cells": [ {{field}} ] }, "continued": { "cells": [ "x" ] }, "rows": [ { "cells": [ "y" ] } ] } } ] """), check: true) is null);
        foreach (string place in (string[])["header", "footer"])
        {
            string json = $$"""{ "version": 1, "{{place}}": {{field}}, "content": { "type": "spacer", "height": 1 } }""";
            var (_, sans) = New();
            string e = Refusal("in the " + place, () => DocumentTemplate.Parse(json).Validate(Resources(sans)));
            Check($"the {place} is named", e.Contains($"$.{place}.name") && e.Contains("the " + place), e);
        }
        // A part is read when it is defined too, before anyone knows where it is used.
        const string part = """{ "version": 1, "parts": { "p": { "type": "textField", "name": "a" } }, "content": { "type": "part", "name": "p" } }""";
        Equal("a field in a part", 1, PdfDocument.Open(Render(part)).Form.Fields.Count);
    }

    private static void FromCode()
    {
        var (doc, sans) = New();
        Element content = Tree(new TextStyle(sans, 9));
        TemplateResources resources = Resources(sans);
        string json = DocumentTemplate.From(new FlowDocument { Content = content }, resources).ToJson();
        FlowDocument read = DocumentTemplate.Parse(json).Bind(resources, new TemplateData().Set("name", "{{name}}"));
        read.RenderTo(doc);
        // A font belongs to one document, so the tree is made again for the other.
        var (inCode, family) = New();
        new FlowDocument { Content = Tree(new TextStyle(family, 9)) }.RenderTo(inCode);
        Check("a tree with fields draws the same after JSON", inCode.ToArray().AsSpan().SequenceEqual(doc.ToArray()));
        Equal("and is written the same again", json, DocumentTemplate.From(new FlowDocument { Content = read.Content }, resources).ToJson());
        Check("defaults are left out", !json.Contains("\"labelGap\": 3") && !json.Contains("\"fontSize\": 10") && !json.Contains("\"height\": 44") && !json.Contains("false"), json);
    }

    private static Element Tree(TextStyle s) =>
        new Column(
            new TextField("a", "{{name}}") { Label = new TextBlock("A", s), LabelGap = 6, MaxLength = 9, Background = Color.Gray(0.9), ReadOnly = true },
            new TextField("b") { Lines = 3, FontSize = 8, Description = "B" },
            new TextField("c") { Height = 50 },
            new CheckBoxField("d", true) { Size = 9, Align = HAlign.Right, Label = new TextBlock("D", s), LabelGap = 2 },
            new RadioButtonField("e", "x"), new RadioButtonField("e", "y", true) { Size = 8, Align = HAlign.Center },
            new ComboBoxField("f", ["x", "y"], "y"), new ComboBoxField("g", [], "own") { Editable = true, FontSize = 12, Height = 40 },
            new ListBoxField("h", ["x", "y"]) { Values = ["x", "y"], MultiSelect = true }, new ListBoxField("i", ["x"]) { Height = 60, FontSize = 0 },
            new SignatureField("j"), new SignatureField("k") { Height = 20 }) { Spacing = 4 };

    private static void Limits()
    {
        TemplateData Many(int count) => new TemplateData().Set("many", Enumerable.Range(0, count).Select(i => new TemplateData().Set("n", i)));
        const string fields = """{ "version": 1, "content": { "type": "column", "children": [ { "repeat": "many", "item": { "type": "checkBox", "name": "f.{{n}}", "size": 6 } } ] } }""";
        var (doc, sans) = New();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        DocumentTemplate.Parse(fields).Bind(Resources(sans), Many(TemplateScope.MaxFields)).RenderTo(doc);
        doc.ToArray();
        Equal("as many fields as there may be", TemplateScope.MaxFields, doc.Form.Fields.Count);
        Check("in time", watch.Elapsed.TotalSeconds < 20, watch.Elapsed.ToString());
        string e = Refusal("one more", () => DocumentTemplate.Parse(fields).Bind(Resources(sans), Many(TemplateScope.MaxFields + 1)));
        Check("the limit is said", e.Contains("10000"), e);
        const string options = """{ "version": 1, "content": { "type": "comboBox", "name": "a", "options": [ { "repeat": "many", "item": "{{n}}" } ] } }""";
        e = Refusal("too many options", () => DocumentTemplate.Parse(options).Bind(Resources(sans), Many(5001)));
        Check("the limit of options is said", e.Contains("5000"), e);

        // A place of no width still gives a field the form accepts.
        const string narrow = """{ "version": 1, "content": { "type": "row", "cells": [ { "width": 0, "content": { "type": "signatureField", "name": "a" } }, { "width": 0, "content": { "type": "textField", "name": "b", "value": "x" } } ] } }""";
        Equal("fields in cells of no width", 2, PdfDocument.Open(Render(narrow)).Form.Fields.Count);
    }

    // ---- helpers ----

    private static (PdfDocument, FontFamily) New()
    {
        var doc = new PdfDocument();
        doc.Info.CreationDate = TestData.Date;
        return (doc, new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)));
    }

    private static TemplateResources Resources(FontFamily sans) => new TemplateResources { Numbers = NumberStyle.German }.AddFont("sans", sans);

    private static byte[] Render(string json)
    {
        var (doc, sans) = New();
        DocumentTemplate.Parse(json).Bind(Resources(sans), new TemplateData()).RenderTo(doc);
        return doc.ToArray();
    }

    private static string? Fails(string content, bool check)
    {
        var (_, sans) = New();
        DocumentTemplate template = DocumentTemplate.Parse("""{ "version": 1, "styles": { "s": { "font": "sans", "size": 9 } }, "content": """ + content + "}");
        try
        {
            if (check) template.Validate(Resources(sans));
            template.Bind(Resources(sans), new TemplateData().Set("name", "x").Set("two", [new TemplateData(), new TemplateData()])).RenderTo(New().Item1);
            return null;
        }
        catch (InvalidDataException refused) { return refused.Message; }
    }

    private static string Refusal(string name, Action act)
    {
        try { act(); }
        catch (InvalidDataException refused) { return refused.Message; }
        return name + " was accepted";
    }

    private static void Bad(string name, string content, string path, string says, bool check = true)
    {
        string? message = Fails(content, check);
        Check("template field: " + name, message is not null && message.Contains(path, StringComparison.Ordinal) && message.Contains(says, StringComparison.Ordinal), message ?? "accepted");
    }
}
