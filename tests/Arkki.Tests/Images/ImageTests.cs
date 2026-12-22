using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Layout;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Interlaced PNG images and the EXIF orientation of JPEG photos, with files from other producers under <c>Data/Images</c>.</summary>
internal static class ImageTests
{
    private static byte[] Data(string name) => File.ReadAllBytes(Path.Combine(TestData.Root, "tests", "Arkki.Tests", "Data", "Images", name));

    public static void Run()
    {
        InterlacedFixtures();
        InterlacedEveryFormat();
        DamagedPng();
        Orientation();
        ExifByHand();
        Mutations();
        SharedImages();
    }

    /// <summary>An image drawn many times, on any page, is written once and keeps the name it got first.</summary>
    private static void SharedImages()
    {
        PdfImage red = PdfImage.Load(PngWriter.Write(4, 4, (x, y) => (255, 0, 0, 255), alpha: false));
        PdfImage blue = PdfImage.Load(PngWriter.Write(4, 4, (x, y) => (0, 0, 255, 255), alpha: false));
        var doc = new PdfDocument { Compression = System.IO.Compression.CompressionLevel.NoCompression };
        PdfCanvas first = doc.AddPage(100, 100).Canvas, second = doc.AddPage(100, 100).Canvas;
        first.Image(red, 0, 0, 10, 10);
        first.Image(blue, 20, 0, 10, 10);
        second.Image(blue, 0, 0, 10, 10);
        second.Image(red, 20, 0, 10, 10);
        string pdf = System.Text.Encoding.Latin1.GetString(doc.ToArray());
        Equal("two images drawn twice are written twice, not four times", 2, pdf.Split("/Subtype /Image").Length - 1);
        Check("the second page names the images as the first did", pdf.Contains("/AkI2 Do") && pdf.Contains("/AkI1 Do"));
    }

    /// <summary>The whole file an image ends up in: two images that decode to the same pixels give the same bytes.</summary>
    private static byte[] Embed(PdfImage image)
    {
        var doc = new PdfDocument();
        doc.Info.CreationDate = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        doc.AddPage(100, 100).Canvas.Image(image, 0, 0, 10, 10);
        return doc.ToArray();
    }

    private static void InterlacedFixtures()
    {
        // ffmpeg wrote the interlaced files and Pillow the plain ones, from the same pixels.
        // (The 16-bit pair is ffmpeg's both ways: Pillow reads 16-bit colour its own way.)
        foreach (string name in new[] { "rgb", "rgba", "gray", "palette", "mono", "rgb16" })
        {
            PdfImage plain = PdfImage.Load(Data(name + ".png")), interlaced = PdfImage.Load(Data(name + "-interlaced.png"));
            Equal($"interlaced {name}: width", 13, interlaced.Width);
            Equal($"interlaced {name}: height", 11, interlaced.Height);
            Check($"interlaced {name}: the same pixels as the plain file", Embed(plain).AsSpan().SequenceEqual(Embed(interlaced)));
        }
        Check("an interlaced image with alpha keeps its soft mask", Encoding.Latin1.GetString(Embed(PdfImage.Load(Data("rgba-interlaced.png")))).Contains("/SMask"));
        Equal("an interlaced image is downscaled like any other", 6, PdfImage.Load(Data("rgb-interlaced.png"), 6, 6).Width);
        External.QpdfClean("interlaced png", Embed(PdfImage.Load(Data("rgba-interlaced.png"))));
    }

    /// <summary>Every colour type and bit depth PNG has, in sizes where some passes are empty or ragged.</summary>
    private static void InterlacedEveryFormat()
    {
        (int ColorType, int[] Depths)[] formats = [(0, [1, 2, 4, 8, 16]), (2, [8, 16]), (3, [1, 2, 4, 8]), (4, [8, 16]), (6, [8, 16])];
        (int, int)[] sizes = [(1, 1), (2, 3), (5, 1), (1, 6), (8, 8), (9, 17), (33, 20)];
        var failed = new List<string>();
        int cases = 0;
        foreach (var (colorType, depths) in formats)
            foreach (int depth in depths)
                foreach (var (w, h) in sizes)
                {
                    cases++;
                    int Sample(int x, int y, int channel) => (x * 7 + y * 13 + channel * 5 + x * y) & ((1 << depth) - 1);
                    byte[] a = Embed(PdfImage.Load(Png(w, h, colorType, depth, false, Sample)));
                    byte[] b = Embed(PdfImage.Load(Png(w, h, colorType, depth, true, Sample)));
                    if (!a.AsSpan().SequenceEqual(b)) failed.Add($"type {colorType}, {depth} bits, {w}x{h}");
                }
        Check($"interlaced: {cases} combinations of colour type, depth and size decode like the plain image", failed.Count == 0, string.Join("; ", failed));
    }

    private static void DamagedPng()
    {
        byte[] good = Data("rgb-interlaced.png");
        Throws<InvalidDataException>("interlaced PNG cut short", () => PdfImage.Load(good[..(good.Length - 40)]));

        // IHDR starts at byte 8: length, type, then width, height, depth, colour type, compression, filter, interlace.
        byte[] method = (byte[])good.Clone();
        method[8 + 8 + 12] = 2;
        Throws<InvalidDataException>("unknown interlace method", () => PdfImage.Load(method));

        byte[] huge = (byte[])good.Clone();
        BinaryPrimitives.WriteInt32BigEndian(huge.AsSpan(16), 60000);
        BinaryPrimitives.WriteInt32BigEndian(huge.AsSpan(20), 60000);
        long before = GC.GetAllocatedBytesForCurrentThread();
        Throws<InvalidDataException>("a header that claims more pixels than the data holds", () => PdfImage.Load(huge));
        Check("the claimed size is refused before it is allocated", GC.GetAllocatedBytesForCurrentThread() - before < 1 << 20);

        byte[] depth = (byte[])good.Clone();
        depth[8 + 8 + 8] = 3;
        Throws<InvalidDataException>("invalid bit depth", () => PdfImage.Load(depth));
    }

    private static void Orientation()
    {
        string[] matrices =
        [
            "q 32 0 0 -16 10 36 cm", "q -32 0 0 -16 42 36 cm", "q -32 0 0 16 42 20 cm", "q 32 0 0 16 10 20 cm",
            "q 0 16 -32 0 42 20 cm", "q 0 16 32 0 10 20 cm", "q 0 -16 32 0 10 36 cm", "q 0 -16 -32 0 42 36 cm",
        ];
        var sheet = new PdfDocument();
        PdfCanvas all = sheet.AddPage(32, 8 * 20).Canvas;
        for (int k = 1; k <= 8; k++)
        {
            byte[] jpeg = Data($"orientation-{k}.jpg");
            PdfImage image = PdfImage.Load(jpeg);
            Equal($"orientation {k}: width as shown", 32, image.Width);
            Equal($"orientation {k}: height as shown", 16, image.Height);
            Equal($"orientation {k}: the data is passed through", jpeg.Length, image.EncodedLength);

            var doc = new PdfDocument();
            PdfCanvas c = doc.AddPage(100, 100).Canvas;
            c.Image(image, 10, 20, 32, 16);
            string content = Encoding.ASCII.GetString(c.Content);
            Check($"orientation {k}: drawn upright", content.Contains(matrices[k - 1] + " /AkI1 Do Q"), content);
            string pdf = Encoding.Latin1.GetString(doc.ToArray());
            Check($"orientation {k}: the image keeps its stored size", pdf.Contains(k >= 5 ? "/Width 16 /Height 32" : "/Width 32 /Height 16"));

            all.Image(image, 0, (k - 1) * 20, 32, 16);
        }

        // In the flow a turned photo takes the room of the picture as shown: 2 to 1 here.
        PdfImage turned = PdfImage.Load(Data("orientation-6.jpg"));
        Fragment f = new ImageBox(turned, 100, 100).Layout(200, 200).Fragment!;
        Equal("a turned photo in the flow is laid out as shown", 50.0, f.Height);

        byte[] sheetPdf = sheet.ToArray();
        External.QpdfClean("jpeg orientations", sheetPdf);
        if (External.Render(sheetPdf) is not { } px) return;
        (byte R, byte G, byte B) At(int x, int y) { int i = (y * px.Width + x) * 3; return (px.Rgb[i], px.Rgb[i + 1], px.Rgb[i + 2]); }
        for (int k = 1; k <= 8; k++)
        {
            int top = (k - 1) * 20;
            var (tl, tr, bl, br) = (At(8, top + 4), At(24, top + 4), At(8, top + 12), At(24, top + 12));
            Check($"orientation {k}: a viewer shows red, green, blue and yellow quarters in place",
                tl is { R: > 180, G: < 80, B: < 80 } && tr is { R: < 80, G: > 150, B: < 80 } && bl is { R: < 80, G: < 80, B: > 180 } && br is { R: > 180, G: > 170, B: < 80 },
                $"{tl} {tr} {bl} {br}");
        }
    }

    /// <summary>EXIF blocks made by hand: both byte orders, and blocks that say nothing or lie.</summary>
    private static void ExifByHand()
    {
        byte[] bare = WithoutApp1(Data("orientation-1.jpg"));
        Equal("a JPEG without EXIF is upright", 1, PdfImage.Load(bare).Orientation);

        Equal("little-endian EXIF", 6, PdfImage.Load(WithApp1(bare, Exif(little: true, 6))).Orientation);
        Equal("big-endian EXIF", 8, PdfImage.Load(WithApp1(bare, Exif(little: false, 8))).Orientation);
        Equal("a turned image swaps its sides", 16, PdfImage.Load(WithApp1(bare, Exif(little: true, 6))).Width);
        Equal("orientation 0 is read as upright", 1, PdfImage.Load(WithApp1(bare, Exif(little: true, 0))).Orientation);
        Equal("orientation 9 is read as upright", 1, PdfImage.Load(WithApp1(bare, Exif(little: true, 9))).Orientation);
        Equal("an orientation of the wrong type is ignored", 1, PdfImage.Load(WithApp1(bare, Exif(little: true, 6, type: 4))).Orientation);
        Equal("a directory offset past the block is ignored", 1, PdfImage.Load(WithApp1(bare, Exif(little: true, 6, ifdOffset: 5000))).Orientation);
        Equal("an entry count larger than the block is cut to it", 1, PdfImage.Load(WithApp1(bare, Exif(little: true, 6, count: 65535, tag: 0x0100))).Orientation);
        Equal("an APP1 block that is not EXIF (XMP) is skipped", 1, PdfImage.Load(WithApp1(bare, Encoding.ASCII.GetBytes("http://ns.adobe.com/xap/1.0/\0<x/>"))).Orientation);
        Equal("the first EXIF block counts", 3, PdfImage.Load(WithApp1(WithApp1(bare, Exif(little: true, 6)), Exif(little: false, 3))).Orientation);
        Equal("a short EXIF block is ignored", 1, PdfImage.Load(WithApp1(bare, "Exif\0\0II*\0"u8.ToArray())).Orientation);
    }

    private static byte[] Exif(bool little, int orientation, int type = 3, uint ifdOffset = 8, int count = 2, int tag = 0x0112)
    {
        var b = new List<byte>("Exif\0\0"u8.ToArray());
        void U16(int v) { if (little) { b.Add((byte)v); b.Add((byte)(v >> 8)); } else { b.Add((byte)(v >> 8)); b.Add((byte)v); } }
        void U32(uint v) { if (little) { U16((int)(v & 0xFFFF)); U16((int)(v >> 16)); } else { U16((int)(v >> 16)); U16((int)(v & 0xFFFF)); } }
        b.AddRange(little ? "II"u8 : "MM"u8);
        U16(42); U32(ifdOffset);
        U16(count);
        U16(0x010F); U16(2); U32(4); b.AddRange("Ark\0"u8);     // Make, an entry to step over
        U16(tag); U16(type); U32(1); U16(orientation); U16(0);
        U32(0);
        return [.. b];
    }

    /// <summary>The JPEG with an APP1 segment right after the start marker.</summary>
    private static byte[] WithApp1(byte[] jpeg, byte[] payload) =>
        [0xFF, 0xD8, 0xFF, 0xE1, (byte)((payload.Length + 2) >> 8), (byte)(payload.Length + 2), .. payload, .. jpeg.AsSpan(2)];

    private static byte[] WithoutApp1(byte[] jpeg)
    {
        var o = new List<byte> { 0xFF, 0xD8 };
        int pos = 2;
        while (jpeg[pos] == 0xFF && jpeg[pos + 1] != 0xDA)
        {
            int len = 2 + BinaryPrimitives.ReadUInt16BigEndian(jpeg.AsSpan(pos + 2));
            if (jpeg[pos + 1] != 0xE1) o.AddRange(jpeg.AsSpan(pos, len));
            pos += len;
        }
        o.AddRange(jpeg.AsSpan(pos));
        return [.. o];
    }

    /// <summary>Image files are file data: a damaged one loads or ends in a documented exception, and never hangs.</summary>
    private static void Mutations()
    {
        int iterations = int.TryParse(Environment.GetEnvironmentVariable("ARKKI_FUZZ_ITERATIONS"), out int n) ? n : 150;
        var rng = new Random(int.TryParse(Environment.GetEnvironmentVariable("ARKKI_FUZZ_SEED"), out int sd) ? sd : 20261220);
        var seeds = Directory.GetFiles(Path.Combine(TestData.Root, "tests", "Arkki.Tests", "Data", "Images")).Order(StringComparer.Ordinal)
            .Where(p => p.EndsWith(".jpg", StringComparison.Ordinal) || p.EndsWith("-interlaced.png", StringComparison.Ordinal)).Select(File.ReadAllBytes).ToList();
        seeds.Add(WithApp1(WithoutApp1(Data("orientation-1.jpg")), Exif(little: false, 5)));
        var failures = new List<string>();
        int cases = 0;
        var task = Task.Run(() =>
        {
            foreach (byte[] seed in seeds)
                for (int i = 0; i < iterations; i++)
                {
                    byte[] mutated = Mutate(seed, rng);
                    cases++;
                    try
                    {
                        PdfImage image = PdfImage.Load(mutated);
                        _ = image.Width + image.Height;
                        // What loads is also drawn and saved, in PDF/A mode every second time: the writer reads the
                        // image's header values too.
                        var doc = new PdfDocument { PdfA3b = cases % 2 == 0, Info = { Title = "fuzz", CreationDate = TestData.Date } };
                        doc.AddPage().Canvas.Image(image, 10, 10, 50, 50);
                        doc.ToArray();
                    }
                    catch (Exception e) when (e is InvalidDataException or NotSupportedException) { }
                    catch (InvalidOperationException e) when (e.Message.StartsWith("PDF/A-3b", StringComparison.Ordinal)) { }
                    catch (Exception e) { if (failures.Count < 5) failures.Add($"{e.GetType().Name}: {e.Message} ({Convert.ToBase64String(mutated)})"); }
                }
        });
        bool ended = task.Wait(TimeSpan.FromSeconds(120));
        Check($"image fuzz: {cases} mutated images load or end in a documented exception", ended && failures.Count == 0, ended ? string.Join("\n", failures) : "hang");
    }

    private static byte[] Mutate(byte[] seed, Random rng)
    {
        var d = new List<byte>(seed);
        int edits = rng.Next(1, 5);
        for (int e = 0; e < edits && d.Count > 0; e++)
        {
            int at = rng.Next(d.Count);
            switch (rng.Next(5))
            {
                case 0: d[at] = (byte)rng.Next(256); break;
                case 1: d.RemoveRange(at, Math.Min(rng.Next(1, 32), d.Count - at)); break;
                case 2: d.RemoveRange(at, d.Count - at); break;
                case 3: { int from = rng.Next(d.Count); d.InsertRange(at, d.GetRange(from, Math.Min(16, d.Count - from))); break; }
                case 4: d[at] = (byte)(rng.Next(2) == 0 ? 0 : 0xFF); break;
            }
        }
        return [.. d];
    }

    // ---- A PNG writer for every colour type and depth, plain or Adam7 ---------------------------------

    private static readonly int[] X0 = [0, 4, 0, 2, 0, 1, 0], Y0 = [0, 0, 4, 0, 2, 0, 1], Dx = [8, 8, 4, 4, 2, 2, 1], Dy = [8, 8, 8, 4, 4, 2, 2];

    private static byte[] Png(int width, int height, int colorType, int depth, bool interlace, Func<int, int, int, int> sample)
    {
        int channels = colorType switch { 0 => 1, 2 => 3, 3 => 1, 4 => 2, _ => 4 };
        var raw = new MemoryStream();
        if (!interlace) WriteImage(raw, width, height, (x, y) => (x, y));
        else
            for (int p = 0; p < 7; p++)
            {
                int pass = p;
                int pw = (width - X0[p] + Dx[p] - 1) / Dx[p], ph = (height - Y0[p] + Dy[p] - 1) / Dy[p];
                if (pw > 0 && ph > 0) WriteImage(raw, pw, ph, (x, y) => (X0[pass] + x * Dx[pass], Y0[pass] + y * Dy[pass]));
            }

        void WriteImage(Stream to, int w, int h, Func<int, int, (int X, int Y)> at)
        {
            int stride = (w * channels * depth + 7) / 8, bpp = Math.Max(1, channels * depth / 8);
            byte[] prev = new byte[stride];
            for (int y = 0; y < h; y++)
            {
                var row = new byte[stride];
                int bit = 0;
                for (int x = 0; x < w; x++)
                    for (int c = 0; c < channels; c++)
                    {
                        var (sx, sy) = at(x, y);
                        int v = sample(sx, sy, c);
                        if (depth == 16) { row[bit >> 3] = (byte)(v >> 8); row[(bit >> 3) + 1] = (byte)v; }
                        else if (depth == 8) row[bit >> 3] = (byte)v;
                        else row[bit >> 3] |= (byte)(v << (8 - depth - (bit & 7)));
                        bit += depth;
                    }
                // Each row uses the next filter type, so all five are undone in every pass tall enough.
                int filter = y % 5;
                to.WriteByte((byte)filter);
                for (int i = 0; i < stride; i++)
                {
                    int a = i >= bpp ? row[i - bpp] : 0, b = prev[i], c = i >= bpp ? prev[i - bpp] : 0;
                    int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
                    int predictor = filter switch { 0 => 0, 1 => a, 2 => b, 3 => (a + b) >> 1, _ => pa <= pb && pa <= pc ? a : pb <= pc ? b : c };
                    to.WriteByte((byte)(row[i] - predictor));
                }
                prev = row;
            }
        }

        using var z = new MemoryStream();
        using (var zs = new ZLibStream(z, CompressionLevel.Fastest, leaveOpen: true)) zs.Write(raw.ToArray());
        var ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr, width);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4), height);
        ihdr[8] = (byte)depth; ihdr[9] = (byte)colorType; ihdr[12] = (byte)(interlace ? 1 : 0);

        using var png = new MemoryStream();
        png.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10]);
        Chunk(png, "IHDR", ihdr);
        if (colorType == 3)
        {
            Chunk(png, "PLTE", [.. Enumerable.Range(0, 3 << depth).Select(i => (byte)(i * 29 + 7))]);
            Chunk(png, "tRNS", [255, 128, 0]);
        }
        Chunk(png, "IDAT", z.ToArray());
        Chunk(png, "IEND", []);
        return png.ToArray();
    }

    // Arkki does not check a chunk's CRC, so none is computed here.
    private static void Chunk(Stream s, string type, byte[] data)
    {
        Span<byte> len = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(len, data.Length);
        s.Write(len);
        s.Write(Encoding.ASCII.GetBytes(type));
        s.Write(data);
        s.Write([0, 0, 0, 0]);
    }
}
