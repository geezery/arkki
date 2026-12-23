namespace Arkki.Pdf.Layout;

/// <summary>
/// A column width: a fixed size in points (<see cref="Pt"/>, <see cref="Mm"/>), a share of the remaining space
/// (<see cref="Star"/>), or the width of the content (<see cref="Auto"/>). A share and an automatic width can be kept
/// between a smallest and a largest width with <see cref="Min"/> and <see cref="Max"/>.
/// </summary>
/// <param name="Value">Points for a fixed width, the weight for a share; 0 for an automatic width.</param>
/// <param name="IsStar">True for a share of the remaining space.</param>
public readonly record struct Len(double Value, bool IsStar)
{
    private readonly double _min;
    private readonly double _max;
    private readonly bool _hasMax;

    /// <summary>A fixed width in points.</summary>
    public static Len Pt(double points) => new(points, false);
    /// <summary>A fixed width in millimetres.</summary>
    public static Len Mm(double mm) => new(Unit.Mm(mm), false);
    /// <summary>A share of the width the fixed and automatic columns leave; a weight of 2 takes twice as much as 1.</summary>
    public static Len Star(double weight = 1) => new(weight, true);

    /// <summary>
    /// As wide as the content needs without wrapping (the widest cell of a table column, padding included), within
    /// <paramref name="min"/> and <paramref name="max"/>. When the automatic columns together want more than the room
    /// left by the fixed ones, each gives up width in proportion to what it can spare above its minimum, and its text
    /// wraps. Shares (<see cref="Star"/>) get what the automatic columns leave. Text, images, barcodes and the
    /// containers that hold them say how wide they are; other elements count as zero.
    /// </summary>
    /// <param name="min">The smallest width in points.</param>
    /// <param name="max">The largest width in points; positive infinity for no limit.</param>
    public static Len Auto(double min = 0, double max = double.PositiveInfinity) => new Len(0, false) { IsAuto = true, Min = min, Max = max };

    /// <summary>True for a width taken from the content (<see cref="Auto"/>).</summary>
    public bool IsAuto { get; init; }

    /// <summary>
    /// The smallest width in points a share or an automatic width may get; 0 by default. Setting one on a fixed width
    /// throws <see cref="ArgumentException"/>: set the fixed width itself instead.
    /// </summary>
    public double Min
    {
        get => _min;
        init
        {
            if (!double.IsFinite(value) || value < 0)
                throw new ArgumentOutOfRangeException(nameof(Min), value, "The smallest width is zero or a positive number of points.");
            if (value != 0 && !IsStar && !IsAuto) throw FixedLimit(nameof(Min));
            _min = value;
        }
    }

    /// <summary>
    /// The largest width in points a share or an automatic width may get; positive infinity (the default) for no
    /// limit. Setting one on a fixed width throws <see cref="ArgumentException"/>.
    /// </summary>
    public double Max
    {
        get => _hasMax ? _max : double.PositiveInfinity;
        init
        {
            if (double.IsNaN(value) || value < 0) throw new ArgumentOutOfRangeException(nameof(Max), value, "The largest width is a positive number of points, or positive infinity.");
            if (!double.IsPositiveInfinity(value) && !IsStar && !IsAuto) throw FixedLimit(nameof(Max));
            (_max, _hasMax) = double.IsPositiveInfinity(value) ? (0, false) : (value, true);
        }
    }

    // A limit on a fixed width could only be ignored or fight the width; a template refuses it the same way.
    private static ArgumentException FixedLimit(string name) =>
        new("A smallest or largest width applies to a share (Len.Star) or an automatic width (Len.Auto), not to a fixed width.", name);

    /// <summary>True when the width has a smallest or largest width set.</summary>
    private bool IsLimited => _min > 0 || _hasMax;

    internal static double[] Resolve(IReadOnlyList<Len> lens, double available) => Resolve(lens, available, null);

    /// <summary>
    /// The widths in points: fixed ones as they are, automatic ones from <paramref name="natural"/> (the width the
    /// content of column i wants), and shares from what is left.
    /// </summary>
    internal static double[] Resolve(IReadOnlyList<Len> lens, double available, Func<int, double>? natural)
    {
        bool plain = true;
        foreach (Len l in lens) plain &= !l.IsAuto && !l.IsLimited;
        if (plain)
        {
            // Unchanged since 1.0, so that tables without automatic or limited columns lay out to the same bytes.
            double fixedSum = 0, stars = 0;
            foreach (Len l in lens) { if (l.IsStar) stars += l.Value; else fixedSum += l.Value; }
            double rest = Math.Max(0, available - fixedSum);
            var result = new double[lens.Count];
            for (int i = 0; i < lens.Count; i++)
                result[i] = lens[i].IsStar ? (stars > 0 ? rest * lens[i].Value / stars : 0) : lens[i].Value;
            return result;
        }
        return ResolveLimited(lens, available, natural);
    }

    private static double[] ResolveLimited(IReadOnlyList<Len> lens, double available, Func<int, double>? natural)
    {
        int n = lens.Count;
        var widths = new double[n];
        double fixedSum = 0, autoWant = 0, autoSpare = 0, starMin = 0;
        for (int i = 0; i < n; i++)
        {
            Len l = lens[i];
            if (l.IsAuto)
            {
                // Content that would take any width it is given, such as a cover image without a largest width, takes the room.
                double wanted = natural?.Invoke(i) ?? 0;
                if (!double.IsFinite(wanted) || wanted < 0) wanted = double.IsPositiveInfinity(wanted) ? Math.Max(0, available) : 0;
                double want = Math.Clamp(wanted, l.Min, Math.Max(l.Min, l.Max));
                widths[i] = want;
                autoWant += want;
                autoSpare += want - l.Min;
            }
            else if (l.IsStar) starMin += l.Min;
            else { widths[i] = l.Value; fixedSum += l.Value; }
        }

        double rest = Math.Max(0, available - fixedSum);
        double autoRoom = Math.Max(0, rest - starMin);
        if (autoWant > autoRoom + 0.0001 && autoSpare > 0)
        {
            // The automatic columns give up width in proportion to what each can spare above its minimum.
            double factor = Math.Min(1, (autoWant - autoRoom) / autoSpare);
            autoWant = 0;
            for (int i = 0; i < n; i++)
            {
                if (!lens[i].IsAuto) continue;
                widths[i] -= (widths[i] - lens[i].Min) * factor;
                autoWant += widths[i];
            }
        }

        // The shares divide what is left by weight; one that would pass a limit is held at it and the others share
        // the rest again. Each round settles at least one share, so this ends after at most n rounds.
        double left = Math.Max(0, rest - autoWant);
        var settled = new bool[n];
        for (int round = 0; round <= n; round++)
        {
            double weights = 0, room = left;
            for (int i = 0; i < n; i++)
            {
                if (!lens[i].IsStar) continue;
                if (settled[i]) room -= widths[i];
                else weights += lens[i].Value;
            }
            room = Math.Max(0, room);
            bool changed = false;
            for (int i = 0; i < n; i++)
            {
                if (!lens[i].IsStar || settled[i]) continue;
                double share = weights > 0 ? room * lens[i].Value / weights : 0;
                double held = Math.Clamp(share, lens[i].Min, Math.Max(lens[i].Min, lens[i].Max));
                widths[i] = share;
                if (held != share)
                {
                    widths[i] = held;
                    settled[i] = changed = true;
                    break;
                }
            }
            if (!changed) break;
        }
        return widths;
    }
}
