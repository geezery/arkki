using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Rendering;

/// <summary>A path of lines and cubic curves, as a page or a font gives it.</summary>
internal sealed class Outline
{
    public enum Verb : byte { Move, Line, Curve, Close }

    private readonly List<Verb> _verbs = [];
    private readonly List<double> _points = [];
    private double _startX, _startY;

    public IReadOnlyList<Verb> Verbs => _verbs;
    public IReadOnlyList<double> Points => _points;
    public bool IsEmpty => _verbs.Count == 0;
    public int Length => _points.Count;

    /// <summary>Where the path has come to.</summary>
    public (double X, double Y) Current { get; private set; }

    public void MoveTo(double x, double y)
    {
        _verbs.Add(Verb.Move);
        Add(x, y);
        (_startX, _startY) = (x, y);
    }

    public void LineTo(double x, double y)
    {
        if (IsEmpty) { MoveTo(x, y); return; }
        _verbs.Add(Verb.Line);
        Add(x, y);
    }

    public void CurveTo(double x1, double y1, double x2, double y2, double x3, double y3)
    {
        if (IsEmpty) MoveTo(x1, y1);
        _verbs.Add(Verb.Curve);
        Add(x1, y1); Add(x2, y2); Add(x3, y3);
    }

    /// <summary>A curve with one control point, as TrueType has them.</summary>
    public void QuadraticTo(double x1, double y1, double x2, double y2)
    {
        var (x0, y0) = Current;
        CurveTo(x0 + (x1 - x0) * 2 / 3, y0 + (y1 - y0) * 2 / 3, x2 + (x1 - x2) * 2 / 3, y2 + (y1 - y2) * 2 / 3, x2, y2);
    }

    public void Close()
    {
        if (IsEmpty || _verbs[^1] == Verb.Close) return;
        _verbs.Add(Verb.Close);
        Current = (_startX, _startY);
    }

    public void Rectangle(double x, double y, double width, double height)
    {
        MoveTo(x, y); LineTo(x + width, y); LineTo(x + width, y + height); LineTo(x, y + height); Close();
    }

    /// <summary>Another path, transformed, after this one.</summary>
    public void Append(Outline other, Affine m)
    {
        int at = 0;
        foreach (Verb verb in other._verbs)
        {
            _verbs.Add(verb);
            for (int n = verb switch { Verb.Close => 0, Verb.Curve => 3, _ => 1 }; n > 0; n--, at += 2)
            {
                double x = other._points[at], y = other._points[at + 1];
                Add(m.A * x + m.C * y + m.E, m.B * x + m.D * y + m.F);
            }
        }
    }

    private void Add(double x, double y)
    {
        _points.Add(x); _points.Add(y);
        Current = (x, y);
    }
}
