using Flect.Font.Outline;

namespace Flect.Font.Cff;

internal sealed class CharStringInterpreter(CffIndex globalSubrs, CffIndex localSubrs)
{
    private const int MaxStack = 513;
    private const int MaxDepth = 10;

    private readonly double[] _stack = new double[MaxStack];
    private readonly List<Contour> _contours = [];
    private int _count;
    private int _stems;
    private bool _widthParsed;
    private bool _ended;
    private Vector _current;
    private Contour? _open;

    public double? Width { get; private set; }

    public IReadOnlyList<Contour> Contours => _contours;

    public static (List<Contour> Contours, double? Width) Run(ReadOnlySpan<byte> program, CffIndex globalSubrs, CffIndex localSubrs)
    {
        var interpreter = new CharStringInterpreter(globalSubrs, localSubrs);
        interpreter.Execute(program, 0);
        interpreter.Close();
        return (interpreter._contours, interpreter.Width);
    }

    private void Execute(ReadOnlySpan<byte> code, int depth)
    {
        if (depth > MaxDepth) throw FontError.Damaged();

        for (int index = 0; index < code.Length && !_ended;)
        {
            int b0 = code[index];
            if (b0 >= 32)
            {
                if (b0 <= 246)
                {
                    Push(b0 - 139);
                    index++;
                }
                else if (b0 <= 250)
                {
                    Need(code, index, 2);
                    Push((b0 - 247) * 256 + code[index + 1] + 108);
                    index += 2;
                }
                else if (b0 <= 254)
                {
                    Need(code, index, 2);
                    Push(-(b0 - 251) * 256 - code[index + 1] - 108);
                    index += 2;
                }
                else
                {
                    Need(code, index, 5);
                    var fixedValue = code[index + 1] << 24 | code[index + 2] << 16 | code[index + 3] << 8 | code[index + 4];
                    Push(fixedValue / 65536.0);
                    index += 5;
                }
                continue;
            }

            if (b0 == 28)
            {
                Need(code, index, 3);
                Push((short)(code[index + 1] << 8 | code[index + 2]));
                index += 3;
                continue;
            }

            index++;
            switch (b0)
            {
                case 1:
                case 3:
                case 18:
                case 23:
                    Stems();
                    break;

                case 19:
                case 20:
                    Stems();
                    index += (_stems + 7) / 8;
                    if (index > code.Length) throw FontError.Damaged();
                    break;

                case 21:
                    TakeWidth(2);
                    MoveTo(Arg(_count - 2), Arg(_count - 1));
                    Clear();
                    break;

                case 22:
                    TakeWidth(1);
                    MoveTo(Arg(_count - 1), 0);
                    Clear();
                    break;

                case 4:
                    TakeWidth(1);
                    MoveTo(0, Arg(_count - 1));
                    Clear();
                    break;

                case 5:
                    for (int at = 0; at + 1 < _count; at += 2) LineTo(_stack[at], _stack[at + 1]);
                    Clear();
                    break;

                case 6:
                case 7:
                    {
                        var horizontal = b0 == 6;
                        for (int at = 0; at < _count; at++)
                        {
                            if (horizontal) LineTo(_stack[at], 0);
                            else LineTo(0, _stack[at]);
                            horizontal = !horizontal;
                        }
                        Clear();
                        break;
                    }

                case 8:
                    for (int at = 0; at + 5 < _count; at += 6) CurveTo(_stack[at], _stack[at + 1], _stack[at + 2], _stack[at + 3], _stack[at + 4], _stack[at + 5]);
                    Clear();
                    break;

                case 24:
                    {
                        var at = 0;
                        for (; at + 7 < _count; at += 6) CurveTo(_stack[at], _stack[at + 1], _stack[at + 2], _stack[at + 3], _stack[at + 4], _stack[at + 5]);
                        if (at + 1 < _count) LineTo(_stack[at], _stack[at + 1]);
                        Clear();
                        break;
                    }

                case 25:
                    {
                        var at = 0;
                        for (; at + 7 < _count; at += 2) LineTo(_stack[at], _stack[at + 1]);
                        if (at + 5 < _count) CurveTo(_stack[at], _stack[at + 1], _stack[at + 2], _stack[at + 3], _stack[at + 4], _stack[at + 5]);
                        Clear();
                        break;
                    }

                case 26:
                    {
                        var at = 0;
                        double dx1 = 0;
                        if (_count % 2 == 1) dx1 = _stack[at++];
                        for (; at + 3 < _count; at += 4)
                        {
                            CurveTo(dx1, _stack[at], _stack[at + 1], _stack[at + 2], 0, _stack[at + 3]);
                            dx1 = 0;
                        }
                        Clear();
                        break;
                    }

                case 27:
                    {
                        var at = 0;
                        double dy1 = 0;
                        if (_count % 2 == 1) dy1 = _stack[at++];
                        for (; at + 3 < _count; at += 4)
                        {
                            CurveTo(_stack[at], dy1, _stack[at + 1], _stack[at + 2], _stack[at + 3], 0);
                            dy1 = 0;
                        }
                        Clear();
                        break;
                    }

                case 30:
                case 31:
                    {
                        var horizontal = b0 == 31;
                        for (int at = 0; at + 3 < _count; at += 4)
                        {
                            var last = _count - at == 5 ? _stack[at + 4] : 0;
                            if (horizontal) CurveTo(_stack[at], 0, _stack[at + 1], _stack[at + 2], last, _stack[at + 3]);
                            else CurveTo(0, _stack[at], _stack[at + 1], _stack[at + 2], _stack[at + 3], last);
                            horizontal = !horizontal;
                        }
                        Clear();
                        break;
                    }

                case 10:
                case 29:
                    {
                        if (_count < 1) throw FontError.Damaged();
                        var subrs = b0 == 10 ? localSubrs : globalSubrs;
                        var number = (int)_stack[--_count] + Bias(subrs.Count);
                        if (number < 0 || number >= subrs.Count) throw FontError.Damaged();
                        Execute(subrs[number], depth + 1);
                        break;
                    }

                case 11:
                    return;

                case 14:
                    if (!_widthParsed && (_count == 1 || _count == 5)) Width = _stack[0];
                    _widthParsed = true;
                    if (_count >= 4) throw FontError.Unsupported("msg.fontSeacUnsupported");
                    Clear();
                    Close();
                    _ended = true;
                    return;

                case 12:
                    {
                        if (index >= code.Length) throw FontError.Damaged();
                        int op = code[index++];
                        Flex(op);
                        Clear();
                        break;
                    }

                default:
                    throw FontError.Damaged();
            }
        }
    }

    private void Flex(int op)
    {
        double Value(int at) => at < _count ? _stack[at] : throw FontError.Damaged();

        switch (op)
        {
            case 35:
                CurveTo(Value(0), Value(1), Value(2), Value(3), Value(4), Value(5));
                CurveTo(Value(6), Value(7), Value(8), Value(9), Value(10), Value(11));
                break;

            case 34:
                CurveTo(Value(0), 0, Value(1), Value(2), Value(3), 0);
                CurveTo(Value(4), 0, Value(5), -Value(2), Value(6), 0);
                break;

            case 36:
                CurveTo(Value(0), Value(1), Value(2), Value(3), Value(4), 0);
                CurveTo(Value(5), 0, Value(6), Value(7), Value(8), -(Value(1) + Value(3) + Value(7)));
                break;

            case 37:
                {
                    var dx = Value(0) + Value(2) + Value(4) + Value(6) + Value(8);
                    var dy = Value(1) + Value(3) + Value(5) + Value(7) + Value(9);
                    CurveTo(Value(0), Value(1), Value(2), Value(3), Value(4), Value(5));
                    if (Math.Abs(dx) > Math.Abs(dy)) CurveTo(Value(6), Value(7), Value(8), Value(9), Value(10), -dy);
                    else CurveTo(Value(6), Value(7), Value(8), Value(9), -dx, Value(10));
                    break;
                }

            default:
                throw FontError.Unsupported("msg.fontCharStringUnsupported");
        }
    }

    private void Stems()
    {
        if (!_widthParsed && _count % 2 == 1) Width = _stack[0];
        _widthParsed = true;
        _stems += _count / 2;
        Clear();
    }

    private void TakeWidth(int arguments)
    {
        if (!_widthParsed && _count > arguments) Width = _stack[0];
        _widthParsed = true;
        if (_count < arguments) throw FontError.Damaged();
    }

    private void MoveTo(double dx, double dy)
    {
        Close();
        _current = new Vector(_current.X + dx, _current.Y + dy);
        _open = new Contour(_current);
    }

    private void LineTo(double dx, double dy)
    {
        var contour = Ensure();
        var target = new Vector(_current.X + dx, _current.Y + dy);
        if (!target.Near(_current)) contour.Segments.Add(Segment.Line(target));
        _current = target;
    }

    private void CurveTo(double dx1, double dy1, double dx2, double dy2, double dx3, double dy3)
    {
        var contour = Ensure();
        var first = new Vector(_current.X + dx1, _current.Y + dy1);
        var second = new Vector(first.X + dx2, first.Y + dy2);
        var end = new Vector(second.X + dx3, second.Y + dy3);
        contour.Segments.Add(Segment.Cubic(first, second, end));
        _current = end;
    }

    private Contour Ensure() => _open ??= new Contour(_current);

    private void Close()
    {
        if (_open is { Segments.Count: > 0 } contour) _contours.Add(contour);
        _open = null;
    }

    private void Push(double value)
    {
        if (_count >= MaxStack) throw FontError.Damaged();
        _stack[_count++] = value;
    }

    private double Arg(int at) => at >= 0 && at < _count ? _stack[at] : throw FontError.Damaged();

    private void Clear() => _count = 0;

    private static int Bias(int count) => count < 1240 ? 107 : count < 33900 ? 1131 : 32768;

    private static void Need(ReadOnlySpan<byte> code, int index, int count)
    {
        if (index + count > code.Length) throw FontError.Damaged();
    }
}
