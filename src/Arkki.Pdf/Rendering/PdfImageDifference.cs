using Arkki.Pdf.Rendering;

namespace Arkki.Pdf.Reading;

/// <summary>What differs between two pictures of a page, made by <see cref="PdfPageImage.Compare"/>.</summary>
public sealed class PdfImageDifference
{
    private readonly PdfPageImage _first;

    /// <summary>A bit for each pixel that differs, row by row.</summary>
    private readonly ulong[] _differs;

    private PdfImageDifference(PdfPageImage first, ulong[] differs, int width, int height, int count, IReadOnlyList<PdfBox> areas) =>
        (_first, _differs, Width, Height, DifferentPixels, Areas) = (first, differs, width, height, count, areas);

    /// <summary>The width that was compared, in pixels: that of the wider picture.</summary>
    public int Width { get; }

    /// <summary>The height that was compared, in pixels: that of the higher picture.</summary>
    public int Height { get; }

    /// <summary>How many pixels are not the same in both pictures. A pixel that only one of them has is counted.</summary>
    public int DifferentPixels { get; }

    /// <summary>True when the pictures are of one size and no pixel differs.</summary>
    public bool IsSame => DifferentPixels == 0;

    /// <summary>
    /// Where the pictures differ: a box around each group of differing pixels that lie close together, so that a changed word is
    /// one box and not one for each letter. The boxes are in the coordinates of the first picture's page, as
    /// <see cref="PdfReader.ExtractText(int, PdfBox)"/> takes them, from the top of the page down.
    /// </summary>
    public IReadOnlyList<PdfBox> Areas { get; }

    /// <summary>The first picture in pale grey with every differing pixel in red, as a PNG file: something to look at when a test fails.</summary>
    public byte[] ToPng()
    {
        var rgba = new byte[checked(Width * Height * 4)];
        byte[] first = _first.Data;
        for (int y = 0; y < Height; y++)
            for (int x = 0, o = y * Width * 4; x < Width; x++, o += 4)
            {
                long bit = (long)y * Width + x;
                if ((_differs[bit >> 6] >> (int)(bit & 63) & 1) != 0) (rgba[o], rgba[o + 1], rgba[o + 2]) = (220, 0, 0);
                else
                {
                    // What is the same in both stays to be seen, but faint, so that the red stands out.
                    int grey = 255;
                    if (x < _first.Width && y < _first.Height)
                    {
                        int i = (y * _first.Width + x) * 4, a = first[i + 3];
                        int lightness = (first[i] * 54 + first[i + 1] * 183 + first[i + 2] * 19) >> 8;
                        grey = 255 - (255 - lightness) * a / 255 / 4;
                    }
                    (rgba[o], rgba[o + 1], rgba[o + 2]) = ((byte)grey, (byte)grey, (byte)grey);
                }
                rgba[o + 3] = 255;
            }
        return PngWriter.Write(rgba, Width, Height, _first.Dpi);
    }

    /// <summary>The number of differing pixels and of areas on one line.</summary>
    public override string ToString() => IsSame ? "The pictures are the same."
        : string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{DifferentPixels} of {(long)Width * Height} pixels differ, in {Areas.Count} {(Areas.Count == 1 ? "area" : "areas")}.");

    internal static PdfImageDifference Between(PdfPageImage first, PdfPageImage second, int tolerance)
    {
        int width = Math.Max(first.Width, second.Width), height = Math.Max(first.Height, second.Height);
        var differs = new ulong[((long)width * height + 63) >> 6];
        // Differences are gathered in squares of about a twelfth of an inch: letters of one word then fall into squares that touch.
        int cell = Math.Max(4, (int)Math.Round(first.Dpi / 12)), across = (width + cell - 1) / cell, down = (height + cell - 1) / cell;
        var boxes = new PixelBox?[across * down];
        byte[] a = first.Data, b = second.Data;
        int count = 0;
        for (int y = 0; y < height; y++)
        {
            bool inA = y < first.Height, inB = y < second.Height;
            for (int x = 0; x < width; x++)
            {
                bool same = inA && inB && x < first.Width && x < second.Width && Same(a.AsSpan((y * first.Width + x) * 4, 4), b.AsSpan((y * second.Width + x) * 4, 4), tolerance);
                if (same) continue;
                long bit = (long)y * width + x;
                differs[bit >> 6] |= 1UL << (int)(bit & 63);
                count++;
                ref PixelBox? box = ref boxes[y / cell * across + x / cell];
                box = box is { } had ? new(Math.Min(had.X0, x), had.Y0, Math.Max(had.X1, x + 1), y + 1) : new PixelBox(x, y, x + 1, y + 1);
            }
        }
        return new PdfImageDifference(first, differs, width, height, count, Group(boxes, across, down).ConvertAll(g => first.OnPage(g.X0, g.Y0, g.X1, g.Y1)));
    }

    private static bool Same(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b, int tolerance)
    {
        // Where neither has anything, the colour underneath means nothing.
        if (a[3] == 0 && b[3] == 0) return true;
        for (int k = 0; k < 4; k++) if (Math.Abs(a[k] - b[k]) > tolerance) return false;
        return true;
    }

    /// <summary>Joins the squares that touch, also at a corner, and gives the box around the differing pixels of each group.</summary>
    private static List<PixelBox> Group(PixelBox?[] boxes, int across, int down)
    {
        var groups = new List<PixelBox>();
        var waiting = new Stack<int>();
        for (int start = 0; start < boxes.Length; start++)
        {
            if (boxes[start] is not { } all) continue;
            boxes[start] = null;
            waiting.Push(start);
            while (waiting.TryPop(out int at))
            {
                int row = at / across, column = at % across;
                for (int r = Math.Max(0, row - 1); r <= Math.Min(down - 1, row + 1); r++)
                    for (int c = Math.Max(0, column - 1); c <= Math.Min(across - 1, column + 1); c++)
                    {
                        if (boxes[r * across + c] is not { } next) continue;
                        boxes[r * across + c] = null;
                        all = new(Math.Min(all.X0, next.X0), Math.Min(all.Y0, next.Y0), Math.Max(all.X1, next.X1), Math.Max(all.Y1, next.Y1));
                        waiting.Push(r * across + c);
                    }
            }
            groups.Add(all);
        }
        return groups;
    }
}
