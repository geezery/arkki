namespace Arkki.Pdf.Layout;

/// <summary>
/// An image, or a page of another PDF as a graphic, scaled into a box while keeping its aspect ratio: the whole picture
/// inside the box (<see cref="ImageFit.Contain"/>, the default), or the box filled and the overflow cut off
/// (<see cref="ImageFit.Cover"/>). <see cref="Crop"/> cuts away the sides of the picture first,
/// <see cref="AspectRatio"/> gives the box a shape of its own, and <see cref="Anchor"/> says where the picture sits in it.
/// The order is always the same: crop, fit, anchor, and then the clip that cuts off what is not to be seen.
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

    /// <summary>
    /// The shape of the box as its width divided by its height, such as 3.0 / 4 for a portrait; null (the default) for
    /// none. The box is then as wide as the room allows and its height follows, so it keeps its shape in a column of
    /// any width; it stays within both the largest width and the largest height. With <see cref="ImageFit.Cover"/> the
    /// picture fills the box, and with <see cref="ImageFit.Contain"/> the whole picture stands in it with room to spare
    /// on two sides. From 0.001 to 1000.
    /// </summary>
    public double? AspectRatio
    {
        get => _aspectRatio;
        init => _aspectRatio = value is null or (>= MinAspectRatio and <= MaxAspectRatio) ? value
            : throw new ArgumentOutOfRangeException(nameof(AspectRatio), value, "The aspect ratio is the width divided by the height, from 0.001 to 1000.");
    }

    /// <summary>
    /// Where the picture sits in the box when the two differ in shape: which part is kept when
    /// <see cref="ImageFit.Cover"/> cuts it off, and where the room is left when an <see cref="AspectRatio"/> makes the
    /// box larger than a contained picture. <see cref="ImageAnchor.Center"/> by default. Where the box itself sits in
    /// the width offered is the alignment given to the constructor.
    /// </summary>
    public ImageAnchor Anchor
    {
        get => _anchor;
        init
        {
            value.Validate(nameof(Anchor));
            _anchor = value;
        }
    }

    /// <summary>
    /// What a screen reader says for the picture in a tagged document (<see cref="PdfDocument.Tagged"/>): what it shows. Null (the default) for none.
    /// </summary>
    /// <exception cref="ArgumentException">The box is marked <see cref="Decorative"/>, or the description is blank.</exception>
    public string? Alt
    {
        get => _alt;
        init
        {
            if (value is not null && string.IsNullOrWhiteSpace(value)) throw new ArgumentException("A description says something; null leaves it out.", nameof(Alt));
            if (value is not null && _decorative) throw new ArgumentException("A decoration has no description: set either Alt or Decorative.", nameof(Alt));
            _alt = value;
        }
    }
    private readonly string? _alt;

    /// <summary>
    /// True when the picture tells nothing that the text does not, so that a screen reader passes over it in a tagged
    /// document; false by default.
    /// </summary>
    /// <exception cref="ArgumentException">The box has a description, <see cref="Alt"/>.</exception>
    public bool Decorative
    {
        get => _decorative;
        init
        {
            if (value && _alt is not null) throw new ArgumentException("A decoration has no description: set either Alt or Decorative.", nameof(Decorative));
            _decorative = value;
        }
    }
    private readonly bool _decorative;

    internal const double MinAspectRatio = 0.001, MaxAspectRatio = 1000;

    private readonly double? _aspectRatio;
    private readonly ImageAnchor _anchor = ImageAnchor.Center;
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
            if (_aspectRatio is { } ratio) return Math.Min(_maxWidth, _maxHeight * ratio);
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
        if (_aspectRatio is { } ratio)
        {
            double frameWidth = Math.Max(0, Math.Min(boxWidth, _maxHeight * ratio)), frameHeight = frameWidth / ratio;
            double across = frameWidth / visibleWidth, down = frameHeight / visibleHeight;
            return frameHeight > height + 0.001 ? LayoutResult.None(this)
                : LayoutResult.Full(new ImageFragment(this, frameWidth, frameHeight, width, _fit == ImageFit.Cover ? Math.Max(across, down) : Math.Min(across, down)));
        }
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

        private double Dx(TextDirection direction) => _box._align.Before(Width, _w, direction);

        internal override void Walk(LayoutWalk walk, double x, double y) => walk.Add(this, x + Dx(walk.Direction), y, _w, Height);

        public override void Draw(PdfCanvas canvas, double x, double y)
        {
            double dx = Dx(canvas.Direction);
            // A frame with a shape of its own in a column with no width left has no area to draw in.
            if (_box._aspectRatio is not null && _w <= 0) return;
            canvas.OpenFigure(nameof(ImageBox), _box._alt, _box._decorative, x + dx, y, _w, Height);
            DrawPicture(canvas, x, y, dx);
            canvas.CloseFigure();
        }

        private void DrawPicture(PdfCanvas canvas, double x, double y, double dx)
        {
            if (_box._fit == ImageFit.Contain && _box._crop.IsNone && _box._aspectRatio is null)
            {
                Place(canvas, x + dx, y, _w, Height);
                return;
            }
            // The whole picture is drawn at the scale, placed so the shown part lands on the box where the anchor says,
            // and clipped to the box.
            ImageCrop crop = _box._crop;
            double fullWidth = _box._naturalWidth * _scale, fullHeight = _box._naturalHeight * _scale;
            double shownWidth = fullWidth * (1 - crop.Left - crop.Right), shownHeight = fullHeight * (1 - crop.Top - crop.Bottom);
            // How far the shown part starts outside the box; negative when it starts inside.
            double overX = _box._anchor.Horizontal switch { HAlign.Left => 0, HAlign.Right => shownWidth - _w, _ => (shownWidth - _w) / 2 };
            double overY = _box._anchor.Vertical switch { VAlign.Top => 0, VAlign.Bottom => shownHeight - Height, _ => (shownHeight - Height) / 2 };
            double left = x + dx - crop.Left * fullWidth - overX, top = y - crop.Top * fullHeight - overY;
            bool inside = _box._fit == ImageFit.Contain && _box._aspectRatio is not null;
            if (inside && crop.IsNone)
            {
                Place(canvas, left, top, fullWidth, fullHeight);
                return;
            }
            canvas.Save();
            // A contained picture is smaller than its frame: the cut-away sides would show in the room beside it.
            if (inside) canvas.ClipRect(x + dx - overX, y - overY, shownWidth, shownHeight);
            else canvas.ClipRect(x + dx, y, _w, Height);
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
