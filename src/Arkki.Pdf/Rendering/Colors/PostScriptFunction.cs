using System.Globalization;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Rendering;

/// <summary>A function written as a small PostScript program: numbers, arithmetic, and one part or another by a condition. It has no loops.</summary>
internal sealed class PostScriptFunction
{
    private const int MostSteps = 20_000, MostStack = 100, MostDepth = 32;

    /// <summary>A number, an operator, or a part in braces.</summary>
    private readonly record struct Step(double Number, string? Operator, Step[]? Part);

    private readonly Step[] _program;

    private PostScriptFunction(Step[] program, int steps) => (_program, Steps) = (program, steps);

    /// <summary>How many numbers and operators the program has: no run takes more steps, for it has no loops.</summary>
    public int Steps { get; }

    /// <summary>Reads the program; null when it is not one.</summary>
    public static PostScriptFunction? Parse(byte[] text)
    {
        int at = 0, count = 0;
        Step? main = Next(0);
        return main?.Part is { } program ? new(program, count) : null;

        Step? Next(int depth)
        {
            while (at < text.Length && (PdfParser.IsWhite(text[at]) || text[at] == '%'))
            {
                if (text[at] == '%') while (at < text.Length && text[at] is not ((byte)'\n' or (byte)'\r')) at++;
                else at++;
            }
            if (at >= text.Length || ++count > MostSteps || depth > MostDepth) return null;
            if (text[at] == '{')
            {
                at++;
                var steps = new List<Step>();
                while (Next(depth + 1) is { } step)
                {
                    if (step.Operator == "}") return new(0, null, [.. steps]);
                    steps.Add(step);
                }
                return null;
            }
            if (text[at] == '}') { at++; return new(0, "}", null); }
            int start = at;
            while (at < text.Length && !PdfParser.IsWhite(text[at]) && text[at] is not ((byte)'{' or (byte)'}' or (byte)'%')) at++;
            string word = System.Text.Encoding.Latin1.GetString(text, start, at - start);
            return double.TryParse(word, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && double.IsFinite(v) ? new(v, null, null) : new(0, word, null);
        }
    }

    /// <summary>Runs the program. One that goes wrong gives what it had reached.</summary>
    public void Run(ReadOnlySpan<double> input, Span<double> output, int outputs)
    {
        var stack = new Stack();
        foreach (double v in input) stack.Push(v);
        Run(_program, stack);
        for (int i = Math.Min(outputs, output.Length) - 1; i >= 0; i--) output[i] = stack.Count > 0 ? stack.Pop() : 0;
    }

    private sealed class Stack
    {
        private readonly double[] _items = new double[MostStack];
        public int Count { get; private set; }
        public bool Failed { get; private set; }
        public void Push(double v) { if (Count < MostStack) _items[Count++] = double.IsFinite(v) ? v : 0; else Failed = true; }
        public void Push(bool v) => Push(v ? 1 : 0);
        public double Pop() { if (Count > 0) return _items[--Count]; Failed = true; return 0; }
        public void Copy(int n) { if (n < 0 || n > Count || Count + n > MostStack) { Failed = true; return; } Array.Copy(_items, Count - n, _items, Count, n); Count += n; }
        public void Index(int i) { if (i < 0 || i >= Count) Failed = true; else Push(_items[Count - 1 - i]); }

        public void Roll(int n, int j)
        {
            if (n < 0 || n > Count) { Failed = true; return; }
            if (n == 0) return;
            double[] part = _items[(Count - n)..Count];
            j = (j % n + n) % n;
            for (int i = 0; i < n; i++) _items[Count - n + (i + j) % n] = part[i];
        }
    }

    private static void Run(Step[] program, Stack s)
    {
        for (int i = 0; i < program.Length && !s.Failed; i++)
        {
            Step step = program[i];
            if (step.Part is not null)
            {
                // A part is run by the word after it, or the one after the next part.
                if (i + 1 < program.Length && program[i + 1].Operator == "if") { if (s.Pop() != 0) Run(step.Part, s); i++; }
                else if (i + 2 < program.Length && program[i + 1].Part is { } other && program[i + 2].Operator == "ifelse") { Run(s.Pop() != 0 ? step.Part : other, s); i += 2; }
            }
            else if (step.Operator is null) s.Push(step.Number);
            else Do(step.Operator, s);
        }
    }

    private static void Do(string op, Stack s)
    {
        double b;
        switch (op)
        {
            case "add": s.Push(s.Pop() + s.Pop()); break;
            case "sub": b = s.Pop(); s.Push(s.Pop() - b); break;
            case "mul": s.Push(s.Pop() * s.Pop()); break;
            case "div": b = s.Pop(); s.Push(s.Pop() / b); break;
            case "idiv": b = Math.Truncate(s.Pop()); s.Push(Math.Truncate(Math.Truncate(s.Pop()) / b)); break;
            case "mod": b = Math.Truncate(s.Pop()); s.Push(Math.Truncate(s.Pop()) % b); break;
            case "neg": s.Push(-s.Pop()); break;
            case "abs": s.Push(Math.Abs(s.Pop())); break;
            case "ceiling": s.Push(Math.Ceiling(s.Pop())); break;
            case "floor": s.Push(Math.Floor(s.Pop())); break;
            case "round": s.Push(Math.Floor(s.Pop() + 0.5)); break;
            case "truncate" or "cvi": s.Push(Math.Truncate(s.Pop())); break;
            case "cvr": break;
            case "sqrt": s.Push(Math.Sqrt(s.Pop())); break;
            // Rounded, because the last bit of these is not the same on every machine.
            case "sin": s.Push((float)Math.Sin(s.Pop() * Math.PI / 180)); break;
            case "cos": s.Push((float)Math.Cos(s.Pop() * Math.PI / 180)); break;
            case "atan": b = s.Pop(); s.Push((float)((Math.Atan2(s.Pop(), b) * 180 / Math.PI + 360) % 360)); break;
            case "exp": b = s.Pop(); s.Push((float)Math.Pow(s.Pop(), b)); break;
            case "ln": s.Push((float)Math.Log(s.Pop())); break;
            case "log": s.Push((float)Math.Log10(s.Pop())); break;
            case "eq": s.Push(s.Pop() == s.Pop()); break;
            case "ne": s.Push(s.Pop() != s.Pop()); break;
            case "gt": b = s.Pop(); s.Push(s.Pop() > b); break;
            case "ge": b = s.Pop(); s.Push(s.Pop() >= b); break;
            case "lt": b = s.Pop(); s.Push(s.Pop() < b); break;
            case "le": b = s.Pop(); s.Push(s.Pop() <= b); break;
            case "and": s.Push((int)s.Pop() & (int)s.Pop()); break;
            case "or": s.Push((int)s.Pop() | (int)s.Pop()); break;
            case "xor": s.Push((int)s.Pop() ^ (int)s.Pop()); break;
            case "not": s.Push(s.Pop() == 0); break; // of a condition, which is what the functions of real files use it for
            case "bitshift": int by = (int)s.Pop(); s.Push(by >= 0 ? (int)s.Pop() << by : (int)s.Pop() >> -by); break;
            case "true": s.Push(1); break;
            case "false": s.Push(0); break;
            case "pop": s.Pop(); break;
            case "exch": s.Roll(2, 1); break;
            case "dup": s.Copy(1); break;
            case "copy": s.Copy((int)s.Pop()); break;
            case "index": s.Index((int)s.Pop()); break;
            case "roll": int j = (int)s.Pop(); s.Roll((int)s.Pop(), j); break;
            default: s.Pop(); break;
        }
    }
}
