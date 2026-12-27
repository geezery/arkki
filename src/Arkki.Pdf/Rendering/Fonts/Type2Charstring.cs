using Arkki.Pdf.Fonts;

namespace Arkki.Pdf.Rendering;

/// <summary>Runs one Type 2 charstring and keeps what it draws.</summary>
internal sealed class Type2Charstring(CffTable font, int fontDict)
{
    private const int MaxDepth = 10, MaxStack = 513, MostSteps = 1_000_000;

    private readonly double[] _stack = new double[MaxStack];
    private readonly double[] _kept = new double[32];
    private int _count, _hints, _steps;
    private double _x, _y;
    private bool _open, _widthSeen;

    public Outline Outline { get; } = new();

    /// <summary>For a letter with an accent: how far the accent is moved, and the codes of the two.</summary>
    public (double Dx, double Dy, int Letter, int Accent)? Accent { get; private set; }

    /// <summary>Draws the glyph; false when its program is damaged.</summary>
    public bool Draw(int glyph)
    {
        bool sound = Run(font.CharStrings[glyph], 0) is not null;
        if (_open) Outline.Close();
        return sound;
    }

    /// <summary>True when the glyph ended, false when a subroutine returned, null for damage.</summary>
    private bool? Run(ReadOnlySpan<byte> code, int depth)
    {
        if (depth > MaxDepth) return null;
        for (int i = 0; i < code.Length;)
        {
            if (++_steps > MostSteps) return null;
            int b = code[i++];
            if (b is 28 or >= 32)
            {
                int length = b switch { 28 => 2, 255 => 4, >= 247 => 1, _ => 0 };
                if (i + length > code.Length || _count == MaxStack) return null;
                _stack[_count++] = b switch
                {
                    28 => (short)(code[i] << 8 | code[i + 1]),
                    255 => (code[i] << 24 | code[i + 1] << 16 | code[i + 2] << 8 | code[i + 3]) / 65536.0,
                    >= 251 => -(b - 251) * 256 - code[i] - 108,
                    >= 247 => (b - 247) * 256 + code[i] + 108,
                    _ => b - 139,
                };
                i += length;
                continue;
            }
            switch (b)
            {
                case 1 or 3 or 18 or 23: Width(_count % 2 != 0); _hints += _count / 2; _count = 0; break;
                case 19 or 20: Width(_count % 2 != 0); _hints += _count / 2; _count = 0; i += (_hints + 7) / 8; break;
                case 21: Width(_count > 2); if (_count < 2) return null; Move(_stack[_count - 2], _stack[_count - 1]); break;
                case 22: Width(_count > 1); if (_count < 1) return null; Move(_stack[_count - 1], 0); break;
                case 4: Width(_count > 1); if (_count < 1) return null; Move(0, _stack[_count - 1]); break;
                case 5: for (int k = 0; k + 1 < _count; k += 2) Line(_stack[k], _stack[k + 1]); _count = 0; break;
                case 6 or 7:
                    for (int k = 0; k < _count; k++) if ((b == 6) == (k % 2 == 0)) Line(_stack[k], 0); else Line(0, _stack[k]);
                    _count = 0;
                    break;
                case 8: Curves(0, _count); _count = 0; break;
                case 24: Curves(0, _count - 2); if (_count >= 2) Line(_stack[_count - 2], _stack[_count - 1]); _count = 0; break;
                case 25:
                    int lines = Math.Max(0, _count - 6);
                    for (int k = 0; k + 1 < lines; k += 2) Line(_stack[k], _stack[k + 1]);
                    Curves(lines, _count);
                    _count = 0;
                    break;
                case 26 or 27: Straight(b == 26); break;
                case 30 or 31: Turning(b == 31); break;
                case 10 or 29:
                    CffIndex subrs = b == 10 ? font.Fonts[fontDict].Subrs : font.GlobalSubrs;
                    if (_count == 0) return null;
                    int number = (int)_stack[--_count] + (subrs.Count < 1240 ? 107 : subrs.Count < 33900 ? 1131 : 32768);
                    if ((uint)number >= (uint)subrs.Count) return null;
                    if (Run(subrs[number], depth + 1) is not false and var outcome) return outcome;
                    break;
                case 11: return false;
                case 14:
                    Width(_count is 1 or 5);
                    if (_count >= 4) Accent = (_stack[_count - 4], _stack[_count - 3], (int)_stack[_count - 2], (int)_stack[_count - 1]);
                    return true;
                case 12:
                    if (i == code.Length || !Escape(code[i++])) return null;
                    break;
                default: _count = 0; break;
            }
        }
        return depth == 0 ? true : false;
    }

    /// <summary>The first operator that clears the stack can have the glyph's width before its numbers.</summary>
    private void Width(bool more)
    {
        if (!_widthSeen && more && _count > 0) Array.Copy(_stack, 1, _stack, 0, --_count);
        _widthSeen = true;
    }

    private void Move(double dx, double dy)
    {
        if (_open) Outline.Close();
        _open = true;
        Outline.MoveTo(_x += dx, _y += dy);
        _count = 0;
    }

    private void Line(double dx, double dy) => Outline.LineTo(_x += dx, _y += dy);

    private void Curve(double dx1, double dy1, double dx2, double dy2, double dx3, double dy3)
    {
        double x1 = _x + dx1, y1 = _y + dy1, x2 = x1 + dx2, y2 = y1 + dy2;
        Outline.CurveTo(x1, y1, x2, y2, _x = x2 + dx3, _y = y2 + dy3);
    }

    private void Curves(int from, int to)
    {
        for (int k = Math.Max(0, from); k + 5 < to; k += 6) Curve(_stack[k], _stack[k + 1], _stack[k + 2], _stack[k + 3], _stack[k + 4], _stack[k + 5]);
    }

    /// <summary>Curves that start and end in one direction: vvcurveto and hhcurveto.</summary>
    private void Straight(bool vertical)
    {
        int k = _count % 4 == 1 ? 1 : 0;
        double aside = k == 1 ? _stack[0] : 0;
        for (; k + 3 < _count; k += 4, aside = 0)
        {
            if (vertical) Curve(aside, _stack[k], _stack[k + 1], _stack[k + 2], 0, _stack[k + 3]);
            else Curve(_stack[k], aside, _stack[k + 1], _stack[k + 2], _stack[k + 3], 0);
        }
        _count = 0;
    }

    /// <summary>Curves that start in one direction and end in the other, by turns: vhcurveto and hvcurveto.</summary>
    private void Turning(bool horizontal)
    {
        for (int k = 0; k + 3 < _count; k += 4, horizontal = !horizontal)
        {
            double last = _count - k == 5 ? _stack[k + 4] : 0;
            if (horizontal) Curve(_stack[k], 0, _stack[k + 1], _stack[k + 2], last, _stack[k + 3]);
            else Curve(0, _stack[k], _stack[k + 1], _stack[k + 2], _stack[k + 3], last);
        }
        _count = 0;
    }

    private double Pop() => _count > 0 ? _stack[--_count] : 0;
    private void Push(double v) { if (_count < MaxStack) _stack[_count++] = double.IsFinite(v) ? v : 0; }

    private bool Escape(int op)
    {
        double[] s = _stack;
        double a, b;
        switch (op)
        {
            case 34 when _count >= 7: // hflex
                Curve(s[0], 0, s[1], s[2], s[3], 0);
                Curve(s[4], 0, s[5], -s[2], s[6], 0);
                _count = 0;
                return true;
            case 35 when _count >= 12: Curves(0, 12); _count = 0; return true; // flex
            case 36 when _count >= 9: // hflex1
                Curve(s[0], s[1], s[2], s[3], s[4], 0);
                Curve(s[5], 0, s[6], s[7], s[8], -(s[1] + s[3] + s[7]));
                _count = 0;
                return true;
            case 37 when _count >= 11: // flex1
                double dx = s[0] + s[2] + s[4] + s[6] + s[8], dy = s[1] + s[3] + s[5] + s[7] + s[9];
                bool flat = Math.Abs(dx) > Math.Abs(dy);
                Curve(s[0], s[1], s[2], s[3], s[4], s[5]);
                Curve(s[6], s[7], s[8], s[9], flat ? s[10] : -dx, flat ? -dy : s[10]);
                _count = 0;
                return true;
            case 34 or 35 or 36 or 37: return false;
            case 0: _count = 0; return true; // dotsection
            case 3: b = Pop(); a = Pop(); Push(a != 0 && b != 0 ? 1 : 0); return true;
            case 4: b = Pop(); a = Pop(); Push(a != 0 || b != 0 ? 1 : 0); return true;
            case 5: Push(Pop() == 0 ? 1 : 0); return true;
            case 9: Push(Math.Abs(Pop())); return true;
            case 10: b = Pop(); Push(Pop() + b); return true;
            case 11: b = Pop(); Push(Pop() - b); return true;
            case 12: b = Pop(); Push(Pop() / b); return true;
            case 14: Push(-Pop()); return true;
            case 15: b = Pop(); Push(Pop() == b ? 1 : 0); return true;
            case 18: Pop(); return true;
            case 20: b = Pop(); a = Pop(); if (b is >= 0 and < 32) _kept[(int)b] = a; return true;
            case 21: b = Pop(); Push(b is >= 0 and < 32 ? _kept[(int)b] : 0); return true;
            case 22: b = Pop(); a = Pop(); double no = Pop(), yes = Pop(); Push(a <= b ? yes : no); return true;
            case 23: Push(0.5); return true; // a random number, which here is always the same
            case 24: b = Pop(); Push(Pop() * b); return true;
            case 26: Push(Math.Sqrt(Pop())); return true;
            case 27: a = Pop(); Push(a); Push(a); return true;
            case 28: b = Pop(); a = Pop(); Push(b); Push(a); return true;
            case 29: int at = (int)Math.Clamp(Pop(), 0, MaxStack); Push(at < _count ? _stack[_count - 1 - at] : 0); return true;
            case 30:
                int by = (int)Pop(), n = (int)Pop();
                if (n < 0 || n > _count) return false;
                if (n == 0) return true;
                double[] part = _stack[(_count - n).._count];
                for (int i = 0; i < n; i++) _stack[_count - n + (i + (by % n + n) % n) % n] = part[i];
                return true;
            default: _count = 0; return true;
        }
    }
}
