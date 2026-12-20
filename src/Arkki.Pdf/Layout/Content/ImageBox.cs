namespace Arkki.Pdf.Layout;

/// <summary>An image, or a page of another PDF as a graphic, scaled to fit inside a maximum box while keeping its aspect ratio.</summary>
public sealed class ImageBox : Element
{
    private readonly PdfImage? _image;
    private readonly PdfGraphic? _graphic;
    private readonly double _maxWidth, _maxHeight, _naturalWidth, _naturalHeight;
    private readonly HAlign _align;

    /// <summary>Places an image at most <paramref name="maxWidth"/> wide and <paramref name="maxHeight"/> tall, in points.</summary>
    public ImageBox(PdfImage image, double maxWidth, double maxHeight, HAlign align = HAlign.Left)
    {
        ArgumentNullException.ThrowIfNull(image);
        _image = image;
        (_maxWidth, _maxHeight, _naturalWidth, _naturalHeight, _align) = (maxWidth, maxHeight, image.Width, image.Height, align);
    }

    /// <summary>Places a page graphic, such as a vector logo, at most <paramref name="maxWidth"/> wide and <paramref name="maxHeight"/> tall, in points.</summary>
    public ImageBox(PdfGraphic graphic, double maxWidth, double maxHeight, HAlign align = HAlign.Left)
    {
        ArgumentNullException.ThrowIfNull(graphic);
        _graphic = graphic;
        (_maxWidth, _maxHeight, _naturalWidth, _naturalHeight, _align) = (maxWidth, maxHeight, graphic.Width, graphic.Height, align);
    }

    /// <summary>The image drawn; null when the box holds a page graphic.</summary>
    internal PdfImage? Image => _image;
    /// <summary>The page graphic drawn; null when the box holds an image.</summary>
    internal PdfGraphic? Graphic => _graphic;
    /// <summary>The largest width the content may take, in points.</summary>
    internal double MaxWidth => _maxWidth;
    /// <summary>The largest height the content may take, in points.</summary>
    internal double MaxHeight => _maxHeight;
    /// <summary>Where the content sits in the width offered.</summary>
    internal HAlign Align => _align;

    /// <inheritdoc />
    public override LayoutResult Layout(double width, double height)
    {
        double scale = Math.Min(Math.Min(_maxWidth, width) / _naturalWidth, _maxHeight / _naturalHeight);
        double w = _naturalWidth * scale, h = _naturalHeight * scale;
        return h > height + 0.001 ? LayoutResult.None(this) : LayoutResult.Full(new ImageFragment(this, w, h, width));
    }

    private sealed class ImageFragment : Fragment
    {
        private readonly ImageBox _box;
        private readonly double _w;

        public ImageFragment(ImageBox box, double w, double h, double width)
        {
            _box = box; _w = w; Width = width; Height = h;
        }

        public override void Draw(PdfCanvas canvas, double x, double y)
        {
            double dx = _box._align switch { HAlign.Right => Width - _w, HAlign.Center => (Width - _w) / 2, _ => 0 };
            if (_box._image is { } image) canvas.Image(image, x + dx, y, _w, Height);
            else canvas.Graphic(_box._graphic!, x + dx, y, _w, Height);
        }
    }
}
