namespace Arkki.Pdf.Rendering;

/// <summary>Where painting shows: a box of pixels and, for any other shape, how much of each pixel in it.</summary>
internal sealed class Clip
{
    public PixelBox Box { get; }

    /// <summary>The share of each pixel of the box, row by row; null when all of the box shows.</summary>
    public byte[]? Mask { get; }

    /// <summary>What the clip takes in memory.</summary>
    public long Bytes => Mask?.Length ?? 0;

    public Clip(PixelBox box, byte[]? mask = null)
    {
        Box = box;
        Mask = box.IsEmpty ? null : mask;
    }

    public ReadOnlySpan<byte> Row(int x, int y, int count) => Mask.AsSpan((y - Box.Y0) * Box.Width + x - Box.X0, count);

    /// <summary>What is left within a path too.</summary>
    public Clip Within(FlatPath path, bool evenOdd, Rasterizer rasterizer)
    {
        if (!path.IsSound) return this;
        if (path.AsRectangle() is { } r)
        {
            // A rectangle shows every pixel it touches, so two that meet leave no line between them.
            PixelBox pixels = Box.Intersect(PixelBox.Around([(r.X0, r.Y0), (r.X1, r.Y1)]));
            return Mask is null || pixels.IsEmpty ? new Clip(pixels) : new Clip(pixels, Cut(pixels));
        }
        PixelBox box = Box.Intersect(PixelBox.Around(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(path.Points)));
        if (box.IsEmpty) return new Clip(PixelBox.Empty);
        var mask = new byte[checked(box.Width * box.Height)];
        rasterizer.Fill(path, evenOdd, box, (x, y, coverage) =>
        {
            Span<byte> row = mask.AsSpan((y - box.Y0) * box.Width + x - box.X0, coverage.Length);
            if (Mask is null) { coverage.CopyTo(row); return; }
            ReadOnlySpan<byte> old = Row(x, y, coverage.Length);
            for (int i = 0; i < row.Length; i++) row[i] = (byte)Pixels.Times(coverage[i], old[i]);
        });
        return new Clip(box, mask);
    }

    private byte[] Cut(PixelBox box)
    {
        var mask = new byte[box.Width * box.Height];
        for (int y = box.Y0; y < box.Y1; y++) Row(box.X0, y, box.Width).CopyTo(mask.AsSpan((y - box.Y0) * box.Width));
        return mask;
    }
}
