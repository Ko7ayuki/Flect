using Flect.Font.Outline;
using Flect.Font.Sfnt;

namespace Flect.Font.Cff;

internal static class CharStringEncoder
{
    private const int MaxArguments = 48;
    private const int RMoveTo = 21;
    private const int RLineTo = 5;
    private const int RRCurveTo = 8;
    private const int EndChar = 14;

    public static byte[] Encode(IEnumerable<Contour> contours, int? width)
    {
        var writer = new FontWriter(64);
        var arguments = new List<int>(MaxArguments);
        var pendingOperator = -1;
        var widthPending = width;
        int currentX = 0, currentY = 0;

        void Flush()
        {
            if (pendingOperator < 0) return;
            foreach (var argument in arguments) WriteNumber(writer, argument);
            writer.U8(pendingOperator);
            arguments.Clear();
            pendingOperator = -1;
        }

        void Emit(int op, params int[] values)
        {
            if (pendingOperator != op || arguments.Count + values.Length > MaxArguments || op == RMoveTo) Flush();
            if (op == RMoveTo && widthPending is { } value)
            {
                arguments.Add(value);
                widthPending = null;
            }
            pendingOperator = op;
            arguments.AddRange(values);
            if (op == RMoveTo) Flush();
        }

        foreach (var contour in contours)
        {
            var segments = contour.Segments;
            if (segments.Count == 0) continue;

            var start = contour.Start.Round();
            var startX = (int)start.X;
            var startY = (int)start.Y;
            Emit(RMoveTo, startX - currentX, startY - currentY);
            currentX = startX;
            currentY = startY;

            for (int index = 0; index < segments.Count; index++)
            {
                var segment = segments[index];
                var end = segment.End.Round();
                int endX = (int)end.X, endY = (int)end.Y;
                var closing = index == segments.Count - 1 && endX == startX && endY == startY;

                if (!segment.Curve)
                {
                    if (closing || (endX == currentX && endY == currentY)) continue;
                    Emit(RLineTo, endX - currentX, endY - currentY);
                }
                else
                {
                    var first = segment.First.Round();
                    var second = segment.Second.Round();
                    int firstX = (int)first.X, firstY = (int)first.Y, secondX = (int)second.X, secondY = (int)second.Y;
                    Emit(RRCurveTo, firstX - currentX, firstY - currentY, secondX - firstX, secondY - firstY, endX - secondX, endY - secondY);
                }
                currentX = endX;
                currentY = endY;
            }
        }

        Flush();
        if (widthPending is { } remaining) WriteNumber(writer, remaining);
        writer.U8(EndChar);
        return writer.ToArray();
    }

    private static void WriteNumber(FontWriter writer, int value)
    {
        if (value is >= -107 and <= 107)
        {
            writer.U8(value + 139);
        }
        else if (value is >= 108 and <= 1131)
        {
            value -= 108;
            writer.U8((value >> 8) + 247);
            writer.U8(value & 0xFF);
        }
        else if (value is >= -1131 and <= -108)
        {
            value = -value - 108;
            writer.U8((value >> 8) + 251);
            writer.U8(value & 0xFF);
        }
        else if (value is >= short.MinValue and <= short.MaxValue)
        {
            writer.U8(28);
            writer.U16((ushort)(short)value);
        }
        else
        {
            throw FontError.Damaged();
        }
    }
}
