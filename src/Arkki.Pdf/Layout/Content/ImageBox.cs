namespace Arkki.Pdf.Layout;

/// <summary>
/// An image, or a page of another PDF as a graphic, scaled into a box while keeping its aspect ratio: the whole picture
/// inside the box (<see cref="ImageFit.Contain"/>, the default), or the box filled and the overflow cut off
/// (<see cref="ImageFit.Cover"/>). <see cref="Crop"/> cuts away the sides of the picture first.
/// </summary>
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

    /// <summary>
    /// How the picture fits the box: <see cref="ImageFit.Contain"/> (the default) keeps all of it and shrinks the box to it;
    /// <see cref="ImageFit.Cover"/> fills a box as wide as the room allows, up to the maximum width, and exactly the maximum
    /// height, cutting off what overflows.
    /// </summary>
    public ImageFit Fit
    {
        get => _fit;
        init
        {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(Fit), value, "Use ImageFit.Contain or ImageFit.Cover.");
            _fit = value;
        }
    }

    /// <summary>The sides cut away from the picture before it is fitted; <see cref="ImageCrop.None"/> by default.</summary>
    public ImageCrop Crop
    {
        get => _crop;
        init
        {
            value.Validate(nameof(Crop));
            _crop = value;
        }
    }

    private readonly ImageFit _fit;
    private readonly ImageCrop _crop;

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

    internal override double NaturalWidth
    {
        get
        {
            if (_fit == ImageFit.Cover) return _maxWidth;
            double visibleWidth = _naturalWidth * (1 - _crop.Left - _crop.Right), visibleHeight = _naturalHeight * (1 - _crop.Top - _crop.Bottom);
            return visibleWidth * Math.Min(_maxWidth / visibleWidth, _maxHeight / visibleHeight);
        }
    }

    /// <inheritdoc />
    public override LayoutResult Layout(double width, double height)
    {
        // The part of the picture that is shown, in the picture's own units.
        double visibleWidth = _naturalWidth * (1 - _crop.Left - _crop.Right), visibleHeight = _naturalHeight * (1 - _crop.Top - _crop.Bottom);
        double boxWidth = Math.Min(_maxWidth, width);
        double scale = _fit == ImageFit.Cover
            ? Math.Max(boxWidth / visibleWidth, _maxHeight / visibleHeight)
            : Math.Min(boxWidth / visibleWidth, _maxHeight / visibleHeight);
        double w = _fit == ImageFit.Cover ? boxWidth : visibleWidth * scale, h = _fit == ImageFit.Cover ? _maxHeight : visibleHeight * scale;
        return h > height + 0.001 ? LayoutResult.None(this) : LayoutResult.Full(new ImageFragment(this, w, h, width, scale));
    }

    private sealed class ImageFragment : Fragment
    {
        private readonly ImageBox _box;
        private readonly double _w, _scale;

        public ImageFragment(ImageBox box, double w, double h, double width, double scale)
        {
            _box = box; _w = w; Width = width; Height = h; _scale = scale;
        }

        private double Dx => _box._align switch { HAlign.Right => Width - _w, HAlign.Center => (Width - _w) / 2, _ => 0 };

        internal override void Walk(LayoutWalk walk, double x, double y) => walk.Add(this, x + Dx, y, _w, Height);

        public override void Draw(PdfCanvas canvas, double x, double y)
        {
            double dx = Dx;
            if (_box._fit == ImageFit.Contain && _box._crop.IsNone)
            {
                Place(canvas, x + dx, y, _w, Height);
                return;
            }
            // The whole picture is drawn at the scale, placed so the shown part lands on the box (centred when it
            // overflows), and clipped to the box.
            ImageCrop crop = _box._crop;
            double fullWidth = _box._naturalWidth * _scale, fullHeight = _box._naturalHeight * _scale;
            double shownWidth = fullWidth * (1 - crop.Left - crop.Right), shownHeight = fullHeight * (1 - crop.Top - crop.Bottom);
            double left = x + dx - crop.Left * fullWidth - (shownWidth - _w) / 2;
            double top = y - crop.Top * fullHeight - (shownHeight - Height) / 2;
            canvas.Save();
            canvas.ClipRect(x + dx, y, _w, Height);
            Place(canvas, left, top, fullWidth, fullHeight);
            canvas.Restore();
        }

        private void Place(PdfCanvas canvas, double x, double y, double width, double height)
        {
            if (_box._image is { } image) canvas.Image(image, x, y, width, height);
            else canvas.Graphic(_box._graphic!, x, y, width, height);
        }
    }
}
