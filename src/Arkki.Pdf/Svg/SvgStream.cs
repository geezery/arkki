using System.Buffers.Text;
using System.Globalization;
using Arkki.Pdf.Internal;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Svg;

/// <summary>
/// A content stream being drawn, with the resources it names. It knows its own transformation and what is set, so nothing
/// is set twice.
/// </summary>
internal sealed class SvgStream
{
    private readonly SortedDictionary<string, SortedDictionary<string, int>> _resources = new(StringComparer.Ordinal);
    private readonly Stack<(Affine Ctm, Dictionary<string, string> Set)> _saved = new();
    private Dictionary<string, string> _set = [];

    public ByteBuf Out { get; } = new(1024);

    /// <summary>From the space drawn in now to the space the stream began in.</summary>
    public Affine Ctm { get; private set; } = Affine.Identity;

    /// <summary>Writes a number with up to six decimals and a space: a drawing may be made in units of its own, and scaled up later.</summary>
    public static ByteBuf Num(ByteBuf b, double v)
    {
        v = double.IsFinite(v) ? Math.Clamp(Math.Round(v, 6), -1e12, 1e12) : 0;
        if (v == Math.Floor(v)) return b.Int((long)v).Sp();
        Span<byte> tmp = stackalloc byte[32];
        Utf8Formatter.TryFormat((decimal)v, tmp, out int n);
        ReadOnlySpan<byte> text = tmp[..n];
        if (text.Contains((byte)'.')) text = text.TrimEnd((byte)'0');
        return b.Bytes(text).Sp();
    }

    public SvgStream Num(params ReadOnlySpan<double> values)
    {
        foreach (double v in values) Num(Out, v);
        return this;
    }

    public SvgStream Op(string op)
    {
        Out.Ascii(op).Nl();
        return this;
    }

    public void Save()
    {
        _saved.Push((Ctm, new(_set)));
        Op("q");
    }

    public void Restore()
    {
        (Ctm, _set) = _saved.Pop();
        Op("Q");
    }

    public void Concat(Affine m)
    {
        if (m == Affine.Identity) return;
        Ctm = m.Then(Ctm);
        Num(m.A, m.B, m.C, m.D, m.E, m.F).Op("cm");
    }

    /// <summary>
    /// Sets a part of the graphics state, such as the fill colour, unless this stream has set it to that already. A form
    /// starts with what is set where it is drawn, so the first use always sets it.
    /// </summary>
    public void Set(string what, string op)
    {
        if (_set.GetValueOrDefault(what) == op) return;
        _set[what] = op;
        Op(op);
    }

    /// <summary>The name of a resource in this stream.</summary>
    public string Name(string kind, int target)
    {
        if (!_resources.TryGetValue(kind, out var names)) _resources.Add(kind, names = new(StringComparer.Ordinal));
        string prefix = kind switch { "Font" => "F", "ExtGState" => "G", "Pattern" => "P", "Shading" => "S", _ => "X" };
        string name = prefix + (target < 0 ? "x" + (-target).ToString(CultureInfo.InvariantCulture) : target.ToString(CultureInfo.InvariantCulture));
        names[name] = target;
        return "/" + name;
    }

    /// <summary>Writes the resource dictionary.</summary>
    public void WriteResources(GraphicPiece.Builder b)
    {
        b.Out.Ascii(" /Resources <<");
        foreach (var (kind, names) in _resources)
        {
            b.Out.Ascii(" /").Ascii(kind).Ascii(" <<");
            foreach (var (name, target) in names)
            {
                b.Out.Ascii(" /").Ascii(name).Sp();
                b.Ref(target);
            }
            b.Out.Ascii(" >>");
        }
        b.Out.Ascii(" >>");
    }
}
