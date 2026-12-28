using System.Globalization;
using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Layout;

namespace Arkki.Samples.Showcase;

/// <summary>
/// The energy use of a housing company on one page, whose logo, icons and chart are SVG files: they stay vector, their text
/// is text, and the document is still accessible and archival.
/// </summary>
internal static class EnergyReport
{
    private static readonly Color Ink = Color.FromHex("#17324D"), Muted = Color.FromHex("#5B6B7A"), Heat = Color.FromHex("#D9542B"), Water = Color.FromHex("#1D7FB8"), Power = Color.FromHex("#B07A00"), Line = Color.FromHex("#D9E1E8");

    private const string Logo = """
        <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64">
          <defs>
            <linearGradient id="sky" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#1D7FB8"/><stop offset="1" stop-color="#17324D"/></linearGradient>
            <clipPath id="round"><circle cx="32" cy="32" r="30"/></clipPath>
          </defs>
          <g clip-path="url(#round)">
            <rect width="64" height="64" fill="url(#sky)"/>
            <circle cx="45" cy="19" r="7" fill="gold"/>
            <path d="M0 50q16-12 32-4t32-6v24H0z" fill="#2E8B6F"/>
            <path d="M18 50V30l12-9 12 9v20z" fill="white"/><path d="M26 50v-9h8v9z" fill="#17324D"/>
          </g>
        </svg>
        """;

    // Icons drawn in currentColor: the same file in the colour of each figure.
    private const string Flame = """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><path fill="currentColor" d="M13 2c1 4-5 6-5 12a5 5 0 0 0 9.8 1.4C19 12 17 10 16 8c-.5 2-1.3 3-2.5 3.500C14 8 15 5 13 2z"/></svg>""";
    private const string Drop = """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><path fill="currentColor" d="M12 2.500S5 10.5 5 15a7 7 0 0 0 14 0c0-4.5-7-12.5-7-12.500z"/></svg>""";
    private const string Bolt = """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><path fill="none" stroke="currentColor" stroke-width="2.2" stroke-linejoin="round" d="M13.5 3L5 14h6l-1 7 8.5-11h-6z"/></svg>""";

    private static readonly double[] Last = [41, 38, 33, 22, 12, 7, 6, 7, 13, 23, 31, 38], This = [37, 36, 29, 19, 10, 6, 5, 6, 11, 20, 27, 33];

    public static byte[] Build()
    {
        PdfDocument doc = Typeset.Document("Energy report 2026", "As Oy Rantapolku");
        doc.PdfA = PdfAProfile.A2a;
        var type = new Typeset(doc);
        var body = new TextStyle(type.Sans, 9.5, Ink: Ink, LineHeight: 1.45);
        var small = body with { Size = 8, Ink = Muted };

        Element Figure(string icon, Color color, string value, string what, string change) => new Row { Spacing = 8, VerticalAlign = VAlign.Middle }
            .Add(Len.Pt(30), new ImageBox(PdfGraphic.FromSvg(icon, new SvgOptions { CurrentColor = color }), 30, 30) { Decorative = true })
            .Add(Len.Star(), new Column(new TextBlock(value, body with { Size = 16, Bold = true, Ink = color, LineHeight = 1.2 }), new TextBlock(what, small), new TextBlock(change, small)));

        // The fonts of the chart are the ones of the page: the family its text asks for is given here.
        SvgOptions fonts = new SvgOptions().AddFont("IBM Plex Sans", Faces.Sans, Faces.SansBold, Faces.SansItalic, Faces.SansBoldItalic);
        new FlowDocument
        {
            Margins = Margins.Mm(20, 18, 20, 18),
            Content = new Column(
                new Row { Spacing = 14, VerticalAlign = VAlign.Middle }
                    .Add(Len.Pt(46), new ImageBox(PdfGraphic.FromSvg(Encoding.UTF8.GetBytes(Logo)), 46, 46) { Alt = "As Oy Rantapolku" })
                    .Add(Len.Star(), new Column(new TextBlock("Energy report 2026", body with { Size = 21, Bold = true, LineHeight = 1.2 }) { HeadingLevel = 1 }, new TextBlock("As Oy Rantapolku  \u00B7  48 homes, 3,120 m²", small))),
                new Row { Spacing = 16 }
                    .Add(Len.Star(), Figure(Flame, Heat, "239 MWh", "district heat", "12 % less than in 2025"))
                    .Add(Len.Star(), Figure(Drop, Water, "4,310 m³", "water", "3 % less than in 2025"))
                    .Add(Len.Star(), Figure(Bolt, Power, "31 MWh", "shared electricity", "1 % more than in 2025")),
                new TextBlock("Heat by month", body with { Size = 13, Bold = true }) { HeadingLevel = 2 },
                new ImageBox(PdfGraphic.FromSvg(Chart(), fonts), 482, 260) { Alt = "Heat by month in 2025 and 2026: every month of 2026 took less, January 37 MWh against 41, July 5 against 6." },
                new TextBlock("The heating was balanced in November 2025 and the windows of the north side were sealed. The saving is largest from March to May, when the old settings kept the radiators warm after the cold was over.", body),
                new TextBlock("The logo, the icons and the chart are SVG files, drawn by PdfGraphic.FromSvg.", small)) { Spacing = 16 },
        }.RenderTo(doc);
        return doc.ToArray();
    }

    /// <summary>The chart as a program of yours might write it: any library that writes SVG will do.</summary>
    private static string Chart()
    {
        const int width = 640, height = 320, left = 40, bottom = 280;
        string[] months = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];
        static string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        static double Y(double mwh) => bottom - mwh * 5.5;
        var svg = new StringBuilder($$"""
            <svg xmlns="http://www.w3.org/2000/svg" width="{{width}}" height="{{height}}" viewBox="0 0 {{width}} {{height}}" font-family="IBM Plex Sans, sans-serif" font-size="12">
              <style>
                .grid { stroke: #D9E1E8 } .axis { fill: #5B6B7A } .old { fill: none; stroke: #5B6B7A; stroke-width: 2; stroke-dasharray: 5 4 }
                .bar { fill: url(#heat) } .value { fill: #17324D; font-weight: 600; font-size: 11px }
              </style>
              <defs>
                <linearGradient id="heat" gradientUnits="userSpaceOnUse" x1="0" y1="{{N(Y(40))}}" x2="0" y2="{{bottom}}"><stop stop-color="#D9542B"/><stop offset="1" stop-color="#F2B366"/></linearGradient>
                <marker id="dot" markerWidth="4" markerHeight="4" refX="2" refY="2"><circle cx="2" cy="2" r="1.5" fill="white" stroke="#5B6B7A"/></marker>
              </defs>
            """);
        for (int v = 0; v <= 40; v += 10)
            svg.Append(CultureInfo.InvariantCulture, $"""<path class="grid" d="M{left} {N(Y(v))}H{width}"/><text class="axis" x="{left - 8}" y="{N(Y(v))}" text-anchor="end" dominant-baseline="middle">{v}</text>""");
        for (int m = 0; m < 12; m++)
        {
            double x = left + 10 + m * 50;
            svg.Append($"""<rect class="bar" x="{N(x)}" y="{N(Y(This[m]))}" width="30" height="{N(bottom - Y(This[m]))}" rx="2"/>""");
            svg.Append($"""<text class="value" x="{N(x + 15)}" y="{N(Y(This[m]) + (This[m] > 9 ? 16 : -14))}" text-anchor="middle"{(This[m] > 9 ? " style=\"fill:white\"" : "")}>{N(This[m])}</text>""");
            svg.Append($"""<text class="axis" x="{N(x + 15)}" y="{bottom + 18}" text-anchor="middle">{months[m]}</text>""");
        }
        svg.Append($"""<polyline class="old" marker-start="url(#dot)" marker-mid="url(#dot)" marker-end="url(#dot)" points="{string.Join(' ', Last.Select((v, m) => $"{N(left + 25 + m * 50)},{N(Y(v))}"))}"/>""");
        return svg.Append($"""<text class="axis" x="{width}" y="{height - 4}" text-anchor="end">MWh. Bars: <tspan font-weight="600">2026</tspan>, dashed line: <tspan font-style="italic">2025</tspan></text></svg>""").ToString();
    }
}
