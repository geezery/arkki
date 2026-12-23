using System.Globalization;
using System.Text.Json;
using Arkki.Pdf;
using Arkki.Pdf.Layout;

namespace Arkki.Samples.Showcase;

/// <summary>
/// A Finnish payslip whose look is not in the code: the template is a JSON file, and a theme gives the same template the
/// colours and type of each employer. Its words are in a file for each language, which a translator can edit without seeing the
/// template or the code. The program counts the pay and hands over texts. The people, companies and rates are made up.
/// </summary>
internal static class Payslip
{
    private const string Letterhead = """
        { "type": "row", "verticalAlign": "middle", "cells": [
          { "width": "auto", "content": { "type": "image", "image": "mark", "maxWidth": 30, "maxHeight": 30, "decorative": true } },
          { "width": 9, "content": { "type": "spacer", "height": 1 } },
          { "width": "*", "content": { "type": "column", "children": [
            { "type": "text", "text": "{{employer}}", "style": { "font": "@heading", "size": 13, "bold": true, "ink": "@brand" } },
            { "type": "text", "text": "{{employerAddress}}", "style": { "font": "@text", "size": 7.5, "ink": "@muted" } } ] } },
          { "width": "auto", "content": { "type": "column", "children": [
            { "type": "text", "text": "{{t.title}}", "style": { "font": "@heading", "size": 13, "bold": true, "ink": "@ink" }, "align": "right", "heading": 1 },
            { "type": "text", "text": "{{t.number}} {{number}}  \u00B7  {{t.page}} {{page}} ({{pages}})", "style": { "font": "@text", "size": 7.5, "ink": "@muted" }, "align": "right" } ] } } ] }
        """;

    private sealed record Line(string Code, string Name, decimal? Quantity, string Unit, decimal? Rate, decimal Amount);

    public static byte[] BuildHarbour(string language) => Build(language, "Satama Logistics Oy", "Laiturikatu 2, 00140 Helsinki  \u00B7  Y-tunnus 2718281-8", new TemplateTheme()
        .SetColor("brand", Color.FromHex("#0B3C5D")).SetColor("ink", Color.FromHex("#1B1F23")).SetColor("muted", Color.FromHex("#5D6670")).SetColor("pale", Color.FromHex("#EDF1F4")).SetColor("line", Color.FromHex("#C9D1D8"))
        .SetFont("heading", "sans").SetFont("text", "sans").SetSize("body", 8.5));

    public static byte[] BuildForest(string language) => Build(language, "Metsola Taimitarhat Oy", "Taimitie 40, 41800 Korpilahti  \u00B7  Y-tunnus 1618033-9", TemplateTheme.Parse("""
        { "colors": { "brand": "#2F5D3A", "ink": "#20241F", "muted": "#626A5E", "pale": "#EFF3EA", "line": "#CBD3C4" }, "sizes": { "body": 9 }, "fonts": { "heading": "display", "text": "condensed" } }
        """));

    private static byte[] Build(string language, string employer, string address, TemplateTheme theme)
    {
        var texts = new Texts(language);
        PdfDocument doc = Typeset.Document($"{texts["title"]} 2/2027, {employer}", employer, language);
        doc.SubsetCffFonts = true;
        var type = new Typeset(doc);
        var resources = new TemplateResources { Theme = theme }
            .AddFont("sans", type.Sans).AddFont("condensed", type.Condensed).AddFont("display", type.Display)
            .AddPart("letterhead", Letterhead).AddImage("mark", Pictures.Badge(136, theme.Colors.Single(c => c.Key == "brand").Value));

        DocumentTemplate template = DocumentTemplate.Parse(Faces.Bytes("payslip.json"));
        // A template from a user is checked before it is used: names of fonts, pictures and parts that do not exist fail here.
        template.Validate(resources);
        template.Bind(resources, Data(texts, employer, address)).RenderTo(doc);
        return doc.ToArray();
    }

    private static TemplateData Data(Texts t, string employer, string address)
    {
        const decimal Monthly = 3420m, TaxRate = 19.5m, PensionRate = 7.30m, UnemploymentRate = 0.89m, UnionRate = 1.25m;
        string Money(decimal value) => t.Number(value);
        decimal hourly = Round(Monthly / 160);
        Line Earned(string code, decimal quantity, string unit, decimal rate) => new(code, t[code], quantity, t[unit], rate, Round(quantity * rate));
        Line[] pay = [Earned("1000", 1, "month", Monthly), Earned("1120", 6, "hour", Round(hourly * 1.5m)), Earned("1310", 24.5m, "hour", 1.38m), Earned("1330", 8, "hour", 6.12m), Earned("1810", 19, "day", 8.80m)];
        decimal gross = pay.Sum(l => l.Amount), benefit = pay[^1].Amount;
        Line Taken(string code, decimal rate, decimal of) => new(code, t[code], rate, "%", of, -Round(of * rate / 100));
        Line[] deductions = [Taken("6000", TaxRate, gross), Taken("6100", PensionRate, gross), Taken("6110", UnemploymentRate, gross), Taken("6300", UnionRate, gross), new("6810", t["6810"], 19, t["day"], 8.80m, -benefit)];
        Line[] untaxed = [Earned("5010", 84, "km", 0.55m)];
        decimal net = gross + deductions.Sum(l => l.Amount) + untaxed.Sum(l => l.Amount);

        TemplateData Group(string title, string together, Line[] lines) => new TemplateData().Set("title", title).Set("together", together).Set("sum", Money(lines.Sum(l => l.Amount)))
            .Set("lines", lines.Select(l => new TemplateData().Set("code", l.Code).Set("name", l.Name).Set("quantity", l.Quantity is { } q ? t.Number(q) : "").Set("unit", l.Unit).Set("rate", l.Rate is { } r ? Money(r) : "").Set("amount", Money(l.Amount))));
        TemplateData[] Facts(params (string, string, string, string)[] rows) => [.. rows.Select(r => new TemplateData().Set("a", r.Item1).Set("b", r.Item2).Set("c", r.Item3).Set("d", r.Item4))];
        // January, and this month on top of it.
        TemplateData Total(string name, decimal january, decimal now) => new TemplateData().Set("name", name).Set("now", Money(now)).Set("year", Money(january + now));
        var data = new TemplateData()
            .Set("employer", employer).Set("employerAddress", address).Set("number", "20270214-0117").Set("asOf", t.Date(28, 2, 2027))
            .Set("name", "Ilona Rantanen").Set("street", "Kaislakatu 8 B 12").Set("city", "33200 Tampere")
            .Set("facts", Facts(
                (t["employeeNumber"], "0117", t["period"], $"{t.Date(1, 2, 2027)}\u2013{t.Date(28, 2, 2027)}"),
                (t["identity"], "140391-****", t["paid"], t.Date(26, 2, 2027)),
                (t["job"], t["jobValue"], t["taxCard"], t.Date(1, 2, 2027)),
                (t["department"], t["departmentValue"], t["baseRate"], t.Percent(TaxRate)),
                (t["started"], t.Date(3, 8, 2021), t["extraRate"], t.Percent(41)),
                (t["grade"], "V4", t["limit"], Money(48_600)),
                (t["hours"], t["hoursValue"], t["limitUsed"], Money(3_612.40m + gross))))
            .Set("groups", [Group(t["pay"], t["gross"], pay), Group(t["deductions"], t["deducted"], deductions), Group(t["untaxed"], t["untaxedTotal"], untaxed)])
            .Set("net", Money(net)).Set("account", "FI21 1234 5600 0007 85")
            .Set("totals", [Total(t["gross"], 3_612.40m, gross), Total(t["6000"], 704.42m, -deductions[0].Amount), Total(t["6100"], 263.71m, -deductions[1].Amount),
                Total(t["6110"], 32.15m, -deductions[2].Amount), Total(t["6300"], 45.16m, -deductions[3].Amount), Total(t["untaxed"], 0, untaxed[0].Amount)])
            .Set("leave", Facts((t["leaveEarned"], t.Number(27.5m, 1), "", ""), (t["leaveTaken"], t.Number(10, 1), "", ""), (t["leaveLeft"], t.Number(17.5m, 1), "", ""), (t["flex"], $"+{t.Number(6.25m)} {t["hour"]}", "", ""), (t["sick"], $"0 {t["day"]}", "", "")));
        // The template's own words go in under "t.".
        foreach (var (key, text) in t.All) data.Set("t." + key, text);
        return data;
    }

    /// <summary>
    /// The words of one language and its way of writing numbers and dates. They come from the file, not from the culture data of
    /// the machine, so that a payslip is the same wherever it is made.
    /// </summary>
    private sealed class Texts
    {
        private readonly Dictionary<string, string> _texts;
        private readonly NumberFormatInfo _numbers;

        public Texts(string language)
        {
            _texts = JsonSerializer.Deserialize<Dictionary<string, string>>(Faces.Bytes($"payslip.{language}.json"))!;
            _numbers = new() { NumberGroupSeparator = this["thousandsSeparator"], NumberDecimalSeparator = this["decimalSeparator"], NegativeSign = "\u2212" };
        }

        public IEnumerable<KeyValuePair<string, string>> All => _texts;

        public string this[string key] => _texts[key];

        public string Number(decimal value, int decimals = 2) => value.ToString("N" + decimals, _numbers);

        public string Percent(decimal value) => Number(value, 1) + this["percent"];

        public string Date(int day, int month, int year) => new DateOnly(year, month, day).ToString(this["dateFormat"], CultureInfo.InvariantCulture);
    }

    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
