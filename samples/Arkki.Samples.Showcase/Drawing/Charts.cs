using Arkki.Pdf;
using Arkki.Pdf.Layout;

namespace Arkki.Samples.Showcase;

/// <summary>Charts as elements of the layout: each is a figure with a description for a screen reader.</summary>
internal static class Charts
{
    private static readonly Color Grid = Color.FromHex("#D9DEE3"), Ink = Color.FromHex("#5B6670");

    private static Custom Figure(double height, string alt, Action<PdfCanvas, double, double, double> draw) => new(height, (c, x, y, w) =>
    {
        c.BeginTag(PdfTag.Figure, alt);
        c.Save();
        draw(c, x, y, w);
        c.Restore();
        c.EndTag();
    });

    /// <summary>Columns in groups, one colour for each series, with the scale at the left.</summary>
    public static Element Columns(FontFamily font, double height, string alt, string[] labels, (string Name, Color Color, double[] Values)[] series, double max, int lines = 4) =>
        Figure(height, alt, (c, x, y, w) =>
        {
            double left = x + 28, top = y + 18, bottom = y + height - 16, width = w - 28, group = width / labels.Length;
            Legend(c, font, left, y + 7, series.Select(s => (s.Name, s.Color)));
            Scale(c, font, left, top, bottom, width, 0, max, lines);
            double bar = group * 0.62 / series.Length;
            for (int g = 0; g < labels.Length; g++)
            {
                double start = left + group * g + group * 0.19;
                for (int s = 0; s < series.Length; s++)
                {
                    double h = (bottom - top) * series[s].Values[g] / max;
                    c.SetFillColor(series[s].Color);
                    c.FillRect(start + bar * s, bottom - h, bar - 1.5, h);
                }
                c.SetFillColor(Ink);
                c.TextCentered(font.Regular, 7.5, left + group * (g + 0.5), bottom + 11, labels[g]);
            }
        });

    /// <summary>Smooth lines over a scale; the first series is filled to the axis.</summary>
    public static Element Lines(FontFamily font, double height, string alt, string[] labels, (string Name, Color Color, double[] Values)[] series, double max, int lines = 4, double min = 0) =>
        Figure(height, alt, (c, x, y, w) =>
        {
            double left = x + 28, top = y + 18, bottom = y + height - 16, width = w - 28;
            Legend(c, font, left, y + 7, series.Select(s => (s.Name, s.Color)));
            Scale(c, font, left, top, bottom, width, min, max, lines);
            for (int s = 0; s < series.Length; s++)
            {
                double[] v = series[s].Values;
                var points = v.Select((value, i) => (left + width * i / (v.Length - 1), bottom - (bottom - top) * (value - min) / (max - min))).ToList();
                if (s == 0)
                {
                    c.Save();
                    c.SetOpacity(0.14);
                    c.SetFillColor(series[s].Color);
                    Shapes.Smooth(c, points);
                    c.LineTo(left + width, bottom);
                    c.LineTo(left, bottom);
                    c.ClosePath();
                    c.Fill();
                    c.Restore();
                }
                c.SetStrokeColor(series[s].Color);
                c.SetLineWidth(1.8);
                c.SetLineCap(LineCap.Round);
                c.SetLineJoin(LineJoin.Round);
                if (s > 0) c.SetDash(5, 3);
                Shapes.Smooth(c, points);
                c.Stroke();
                c.SetDash();
                c.SetFillColor(series[s].Color);
                c.FillEllipse(points[^1].Item1 - 3, points[^1].Item2 - 3, 6, 6);
            }
            c.SetFillColor(Ink);
            for (int i = 0; i < labels.Length; i++)
            {
                double at = left + width * i / (labels.Length - 1);
                if (i == 0) c.Text(font.Regular, 7.5, at, bottom + 11, labels[i]);
                else if (i == labels.Length - 1) c.TextRight(font.Regular, 7.5, at, bottom + 11, labels[i]);
                else c.TextCentered(font.Regular, 7.5, at, bottom + 11, labels[i]);
            }
        });

    /// <summary>Shares of a whole as a ring, with their names and percentages beside it.</summary>
    public static Element Ring(FontFamily font, double height, string alt, string centre, string under, (string Name, double Share, Color Color)[] parts) =>
        Figure(height, alt, (c, x, y, w) =>
        {
            double r = height / 2, cx = x + r, cy = y + r, at = 0;
            foreach (var part in parts)
            {
                Shapes.Ring(c, cx, cy, r, r * 0.64, at + 0.003, at + part.Share - 0.003, part.Color);
                at += part.Share;
            }
            c.SetFillColor(Color.Black);
            c.TextCentered(font.Bold, r * 0.3, cx, cy + r * 0.05, centre);
            c.SetFillColor(Ink);
            c.TextCentered(font.Regular, 7, cx, cy + r * 0.05 + 11, under);
            double row = Math.Min(17, height / parts.Length), line = cy - row * (parts.Length - 1) / 2;
            foreach (var part in parts)
            {
                c.SetFillColor(part.Color);
                c.FillRoundedRect(x + height + 14, line - 4, 8, 8, 2);
                c.SetFillColor(Color.Black);
                c.Text(font.Regular, 8.5, x + height + 28, line + 3, part.Name);
                c.TextRight(font.Bold, 8.5, x + w, line + 3, string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{part.Share * 100:0.#} %"));
                line += row;
            }
        });

    /// <summary>A small line without a scale, for a table cell.</summary>
    public static Element Spark(double height, Color color, double[] values, string alt) => Figure(height, alt, (c, x, y, w) =>
    {
        double min = values.Min(), span = Math.Max(1e-9, values.Max() - min);
        var points = values.Select((v, i) => (x + 2 + (w - 6) * i / (values.Length - 1), y + height - 2 - (height - 4) * (v - min) / span)).ToList();
        c.Save();
        c.SetStrokeColor(color);
        c.SetLineWidth(1.1);
        c.SetLineJoin(LineJoin.Round);
        Shapes.Smooth(c, points);
        c.Stroke();
        c.SetFillColor(color);
        c.FillEllipse(points[^1].Item1 - 1.8, points[^1].Item2 - 1.8, 3.6, 3.6);
        c.Restore();
    });

    private static void Legend(PdfCanvas c, FontFamily font, double x, double y, IEnumerable<(string Name, Color Color)> names)
    {
        foreach (var (name, color) in names)
        {
            c.SetFillColor(color);
            c.FillRoundedRect(x, y - 6, 7, 7, 1.5);
            c.SetFillColor(Ink);
            c.Text(font.Regular, 7.5, x + 11, y, name);
            x += 11 + font.Regular.Width(name, 7.5) + 16;
        }
    }

    private static void Scale(PdfCanvas c, FontFamily font, double left, double top, double bottom, double width, double min, double max, int lines)
    {
        c.SetStrokeColor(Grid);
        c.SetLineWidth(0.5);
        for (int i = 0; i <= lines; i++)
        {
            double at = bottom - (bottom - top) * i / lines;
            c.Line(left, at, left + width, at);
            c.SetFillColor(Ink);
            c.TextRight(font.Regular, 7, left - 5, at + 2.4, (min + (max - min) * i / lines).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
        }
    }
}
