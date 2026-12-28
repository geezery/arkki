using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Rendering;

/// <summary>A function of a PDF file (ISO 32000-1, 7.10): numbers in, numbers out. Shadings and spot colours are told by them.</summary>
internal abstract class PdfFunction
{
    private const int MostNumbers = 32, MostDepth = 8;

    protected double[] Domain { get; private init; } = [];
    protected double[]? Range { get; private init; }

    public int Inputs => Domain.Length / 2;
    public abstract int Outputs { get; }

    /// <summary>About how many steps one evaluation takes: who evaluates for every pixel counts them as work.</summary>
    public abstract long Cost { get; }

    protected abstract void Run(ReadOnlySpan<double> input, Span<double> output);

    public void Evaluate(ReadOnlySpan<double> input, Span<double> output)
    {
        Span<double> x = stackalloc double[Inputs];
        for (int i = 0; i < x.Length; i++) x[i] = Limit(i < input.Length ? input[i] : 0, Domain[2 * i], Domain[2 * i + 1]);
        output.Clear();
        Run(x, output);
        if (Range is not null)
            for (int i = 0; i < output.Length && 2 * i + 1 < Range.Length; i++) output[i] = Limit(output[i], Range[2 * i], Range[2 * i + 1]);
    }

    protected static double Limit(double v, double low, double high) => !(v > low) ? low : v > high ? high : v;

    /// <summary>Reads a function, or a list of functions of one result each; null when it cannot be read.</summary>
    /// <param name="reader">The file.</param>
    /// <param name="value">The function.</param>
    /// <param name="charge">Counts the work of reading it.</param>
    /// <param name="depth">How many functions this one is inside.</param>
    public static PdfFunction? Read(PdfReader reader, PdfValue? value, Action<long> charge, int depth = 0)
    {
        value = reader.Resolve(value);
        if (depth > MostDepth) return null;
        if (value is PdfArray list)
        {
            if (list.Items.Count is 0 or > MostNumbers) return null;
            var each = list.Items.Select(f => Read(reader, f, charge, depth + 1)).ToArray();
            return each.Any(f => f is null) ? null : new Several(each!) { Domain = each[0]!.Domain };
        }
        if (value is not PdfDict dict || Numbers(reader, dict.Get("Domain")) is not { Length: >= 2 and <= 2 * MostNumbers } domain || domain.Length % 2 != 0) return null;
        double[]? range = Numbers(reader, dict.Get("Range"));
        try
        {
            switch (reader.Resolve(dict.Get("FunctionType")) is PdfNumber n ? n.IntValue : -1)
            {
                case 0 when value is PdfStream s && range is { Length: >= 2 and <= 2 * MostNumbers }: return Sampled.Read(reader, s, domain, range, charge);
                case 2 when domain.Length == 2:
                    double[] from = Numbers(reader, dict.Get("C0")) ?? [0], to = Numbers(reader, dict.Get("C1")) ?? [1];
                    return from.Length != to.Length || from.Length is 0 or > MostNumbers ? null
                        : new Power(from, to, reader.Resolve(dict.Get("N")) is PdfNumber e ? e.Value : 1) { Domain = domain, Range = range };
                case 3 when domain.Length == 2:
                    if (reader.Resolve(dict.Get("Functions")) is not PdfArray { Items.Count: > 0 and <= 1024 } parts) return null;
                    charge(parts.Items.Count);
                    var functions = parts.Items.Select(f => Read(reader, f, charge, depth + 1)).ToArray();
                    double[] bounds = Numbers(reader, dict.Get("Bounds")) ?? [], encode = Numbers(reader, dict.Get("Encode")) ?? [];
                    return functions.Any(f => f is null) || bounds.Length != functions.Length - 1 || encode.Length < 2 * functions.Length ? null
                        : new Stitched(functions!, [domain[0], .. bounds, domain[1]], encode) { Domain = domain, Range = range };
                case 4 when value is PdfStream s && range is { Length: >= 2 and <= 2 * MostNumbers }:
                    byte[] text = reader.Decode(s);
                    charge(text.Length);
                    return PostScriptFunction.Parse(text) is { } program ? new Calculated(program, range.Length / 2) { Domain = domain, Range = range } : null;
                default: return null;
            }
        }
        catch (Exception e) when (e is NotSupportedException or InvalidDataException && !ReaderLimit.IsLimit(e)) { return null; }
    }

    /// <summary>An array of numbers; null when it is not one.</summary>
    public static double[]? Numbers(PdfReader reader, PdfValue? value)
    {
        if (reader.Resolve(value) is not PdfArray { Items.Count: <= 4096 } a) return null;
        var numbers = new double[a.Items.Count];
        for (int i = 0; i < numbers.Length; i++)
        {
            if (reader.Resolve(a.Items[i]) is not PdfNumber n || !double.IsFinite(n.Value)) return null;
            numbers[i] = n.Value;
        }
        return numbers;
    }

    private sealed class Several(PdfFunction[] each) : PdfFunction
    {
        public override int Outputs => each.Length;
        public override long Cost { get; } = 1 + each.Sum(f => f.Cost);

        protected override void Run(ReadOnlySpan<double> input, Span<double> output)
        {
            for (int i = 0; i < each.Length && i < output.Length; i++) each[i].Evaluate(input, output.Slice(i, 1));
        }
    }

    private sealed class Power(double[] from, double[] to, double exponent) : PdfFunction
    {
        public override int Outputs => from.Length;
        public override long Cost => 2 + from.Length;

        protected override void Run(ReadOnlySpan<double> input, Span<double> output)
        {
            // Rounded, because the last bit of a power is not the same on every machine.
            double t = exponent == 1 ? input[0] : (float)Math.Pow(input[0], exponent);
            if (!double.IsFinite(t)) t = 0;
            for (int i = 0; i < from.Length && i < output.Length; i++) output[i] = from[i] + t * (to[i] - from[i]);
        }
    }

    private sealed class Stitched(PdfFunction[] parts, double[] bounds, double[] encode) : PdfFunction
    {
        public override int Outputs => parts[0].Outputs;
        public override long Cost { get; } = parts.Length + parts.Max(f => f.Cost);

        protected override void Run(ReadOnlySpan<double> input, Span<double> output)
        {
            double x = input[0];
            int k = 0;
            while (k < parts.Length - 1 && x >= bounds[k + 1]) k++;
            double low = bounds[k], high = bounds[k + 1], a = encode[2 * k], b = encode[2 * k + 1];
            parts[k].Evaluate([high > low ? a + (x - low) * (b - a) / (high - low) : a], output);
        }
    }

    private sealed class Calculated(PostScriptFunction program, int outputs) : PdfFunction
    {
        public override int Outputs => outputs;
        public override long Cost => program.Steps + outputs;
        protected override void Run(ReadOnlySpan<double> input, Span<double> output) => program.Run(input, output, outputs);
    }

    /// <summary>A table of values, with straight lines between them.</summary>
    private sealed class Sampled : PdfFunction
    {
        private int[] _size = [];
        private double[] _encode = [], _decode = [];
        private float[] _values = [];
        private int _outputs;

        public override int Outputs => _outputs;
        public override long Cost => (1L << _size.Length) * (_size.Length + _outputs);

        public static Sampled? Read(PdfReader reader, PdfStream stream, double[] domain, double[] range, Action<long> charge)
        {
            int inputs = domain.Length / 2, outputs = range.Length / 2;
            if (inputs > 8 || Numbers(reader, stream.Get("Size")) is not { } sizes || sizes.Length != inputs) return null;
            int bits = reader.Resolve(stream.Get("BitsPerSample")) is PdfNumber b ? b.IntValue : 0;
            if (bits is not (1 or 2 or 4 or 8 or 12 or 16 or 24 or 32)) return null;
            long count = outputs;
            foreach (double s in sizes)
                if (s is < 1 or > 1 << 20 || (count *= (long)s) > 1 << 24) return null;
            byte[] data = reader.Decode(stream);
            if (count * bits > data.Length * 8L) return null;
            charge(count);
            var values = new float[count];
            double most = Math.Pow(2, bits) - 1;
            for (long i = 0, bit = 0; i < count; i++)
            {
                ulong v = 0;
                for (int left = bits; left > 0;)
                {
                    int free = 8 - (int)(bit & 7), take = Math.Min(free, left);
                    v = v << take | (uint)(data[bit >> 3] >> free - take & (1 << take) - 1);
                    bit += take; left -= take;
                }
                values[i] = (float)(v / most);
            }
            double[]? encode = Numbers(reader, stream.Get("Encode")), decode = Numbers(reader, stream.Get("Decode"));
            return new()
            {
                Domain = domain, Range = range, _outputs = outputs, _values = values, _size = [.. sizes.Select(s => (int)s)],
                _encode = encode?.Length == 2 * inputs ? encode : [.. sizes.SelectMany(s => (double[])[0, s - 1])],
                _decode = decode?.Length == 2 * outputs ? decode : range,
            };
        }

        protected override void Run(ReadOnlySpan<double> input, Span<double> output)
        {
            int n = _size.Length;
            Span<int> at = stackalloc int[n];
            Span<double> part = stackalloc double[n];
            for (int i = 0; i < n; i++)
            {
                double low = Domain[2 * i], high = Domain[2 * i + 1];
                double e = high > low ? _encode[2 * i] + (input[i] - low) * (_encode[2 * i + 1] - _encode[2 * i]) / (high - low) : _encode[2 * i];
                e = Limit(e, 0, _size[i] - 1);
                at[i] = Math.Min((int)e, Math.Max(0, _size[i] - 2));
                part[i] = e - at[i];
            }
            for (int corner = 0; corner < 1 << n; corner++)
            {
                double weight = 1;
                long index = 0, stride = 1;
                for (int i = 0; i < n; i++)
                {
                    int up = corner >> i & 1;
                    weight *= up == 1 ? part[i] : 1 - part[i];
                    index += stride * Math.Min(at[i] + up, _size[i] - 1);
                    stride *= _size[i];
                }
                if (weight == 0) continue;
                for (int k = 0; k < _outputs && k < output.Length; k++) output[k] += weight * _values[index * _outputs + k];
            }
            for (int k = 0; k < _outputs && k < output.Length; k++) output[k] = _decode[2 * k] + output[k] * (_decode[2 * k + 1] - _decode[2 * k]);
        }
    }
}
