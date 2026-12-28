using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Redaction;

// Images, forms, inline images, shadings and graphics states with soft masks.
internal sealed partial class ContentRewriter
{
    /// <summary>The unit square an image is painted into, on the page.</summary>
    private Pt[] UnitSquare() => [_g.Ctm.Apply(0, 0), _g.Ctm.Apply(1, 0), _g.Ctm.Apply(1, 1), _g.Ctm.Apply(0, 1)];

    private void XObject(ContentOp op)
    {
        string name = ((PdfName)op.Operands[0]).Encoded;
        if (_res.Lookup("XObject", name) is not PdfStream xobject)
        {
            Changed = true; // paints nothing
            return;
        }
        switch (_ctx.Reader.Resolve(xobject.Get("Subtype")) is PdfName s ? s.Encoded : "")
        {
            case "Image": Image(op, name, xobject); break;
            case "Form":
                Painted(fill: true, stroke: true); // it may paint with what the state holds
                Form(op, name, xobject);
                break;
            default: Changed = true; break; // a PostScript XObject or worse: viewers paint nothing, and it goes
        }
    }

    private void Image(ContentOp op, string name, PdfStream image)
    {
        Pt[] place = UnitSquare();
        // A stencil mask paints with the fill colour; with a pattern over an area the cells could hold what lies there.
        bool stencil = _ctx.Reader.Resolve(image.Get("ImageMask")) is PdfBool { Value: true }, tiled = stencil && Tiled(fill: true, stroke: false);
        var hits = _ctx.Areas.Where(a => Geom.Overlaps(place, a.Rect)).ToList();
        // A blanked image still lies under its area; the check reads it as blanked by the area's own count.
        if (hits.Count == 0 || _ctx.Checking)
        {
            if (stencil) Painted(fill: true, stroke: false);
            _res.Use("XObject", name);
            Emit(op);
            Keeps();
            return;
        }
        Remove();
        int? blanked = tiled || hits.Any(a => Geom.CoversWholly(place, a.Rect)) ? null : _ctx.Output!.Images.Blank(image, _g.Ctm, hits);
        if (blanked is not { } id)
        {
            hits[0].Report.ImagesRemoved++;
            return;
        }
        if (stencil) Painted(fill: true, stroke: false);
        hits[0].Report.ImagesBlanked++;
        Keeps();
        Emit("Do", new PdfName(_res.Add("XObject", new PdfOutputRef(id))));
    }

    /// <summary>
    /// Rewrites a form for this painting of it, with the state it is painted in. An unchanged form keeps its object;
    /// a changed one is copied for this page, so other pages and other paintings keep theirs.
    /// </summary>
    private void Form(ContentOp op, string name, PdfStream form)
    {
        int number = _res.Category("XObject")?.Get(name) is PdfRef r ? r.Number : 0;
        if (RewriteForm(form, _g.Ctm, number) is not { } copy)
        {
            _res.Use("XObject", name);
            Emit(op);
            return;
        }
        Emit("Do", new PdfName(_res.Add("XObject", new PdfOutputRef(copy))));
    }

    /// <summary>Runs a form's content in place; returns the copy's object number when it changed, null when it did not.</summary>
    private int? RewriteForm(PdfStream form, Affine ctm, int number = 0)
    {
        if (!_ctx.ActiveForms.Add(form)) throw new InvalidDataException("A form paints itself, so its content has no end.");
        try
        {
            if (++_ctx.FormDepth > ReaderLimits.FormDepth) throw new InvalidDataException("Forms are nested deeper than any page nests them.");
            if (++_ctx.FormPaintings > ReaderLimits.FormPaintings) throw new InvalidDataException("A page paints forms more often than any page does.");
            byte[] content = _ctx.Decode(form, "A form's content");
            Affine inner = ctm;
            if (_ctx.Reader.Resolve(form.Get("Matrix")) is PdfArray { Items.Count: 6 } m)
            {
                double M(int i) => _ctx.Reader.Resolve(m.Items[i]) is PdfNumber n && double.IsFinite(n.Value) ? n.Value
                    : throw new InvalidDataException("A form's matrix is not six finite numbers.");
                inner = new Affine(M(0), M(1), M(2), M(3), M(4), M(5)).Then(ctm);
            }
            // A form without resources of its own uses those of what paints it (an old, allowed form).
            PdfDict? resources = _ctx.Reader.Resolve(form.Get("Resources")) as PdfDict ?? _res.Source;
            Rect? clip = _g.Clip;
            if (_ctx.Reader.ReadRect(form.Get("BBox")) is { } box)
            {
                Rect boxOnPage = Rect.Around([inner.Apply(box[0], box[1]), inner.Apply(box[2], box[1]), inner.Apply(box[2], box[3]), inner.Apply(box[0], box[3])]);
                clip = clip is { } c ? c.Intersect(boxOnPage) : boxOnPage;
            }
            var child = new ContentRewriter(_ctx, resources, _g with { Ctm = inner, Clip = clip }, _marked.Count > 0 || _withinMarked);
            child.Run(content);
            if (child.Paints) Keeps();
            // A form without a place of its own in the tags numbers its marked content with that of what paints it:
            // this content answers for those sequences, whether the form changed or not.
            if (_ctx.Output?.Tags is { } tags && !tags.OwnsMarks(number)) Note(child.Sequences);
            // An old form without resources takes the page's, which keep only what the page itself uses: it gets its own.
            bool owned = _ctx.Reader.Resolve(form.Get("Resources")) is PdfDict;
            if (_ctx.Checking || !child.Changed && owned) return null;
            if (child.Lost) Remove();
            else Changed = true;
            // What a form saved and did not restore is restored when its painting ends, so nothing needs closing.
            byte[] data = child.ToArray(); // before the resources: writing settles which are used
            var copy = new PdfDict([.. form.Entries.Where(e => e.Key is not ("Resources" or "DecodeParms" or "Metadata" or "PieceInfo" or "StructParents")),
                new("Resources", child.Resources.Build(_ctx.Output!.Filter.Names))]);
            int id = _ctx.Output!.WriteStream(copy, data, "FlateDecode", _ctx.Output.Tags?.KeyOfCopy(number));
            _ctx.Output.Tags?.Copied(_ctx.PageIndex, number, id, child.Sequences);
            return id;
        }
        finally
        {
            _ctx.FormDepth--;
            _ctx.ActiveForms.Remove(form);
        }
    }

    private void InlineImage(ContentOp op)
    {
        var (dict, data) = op.Inline!.Value;
        if (_ctx.Hit(UnitSquare()) is { } area)
        {
            // Inline images are always removed whole: they are small, and have no object to copy.
            if (_ctx.Checking) Violation("An inline image");
            area.Report.ImagesRemoved++;
            Remove();
            return;
        }
        if ((dict.Get("CS") ?? dict.Get("ColorSpace")) is PdfName space && space.Encoded is not ("G" or "RGB" or "CMYK" or "I" or "DeviceGray" or "DeviceRGB" or "DeviceCMYK" or "Indexed"))
            _res.Use("ColorSpace", space.Encoded);
        Painted(fill: true, stroke: false);
        Keeps();
        _out?.InlineImage(dict, data);
    }

    /// <summary>A shading fills the whole clip; one whose clip reaches an area is removed whole, as it cannot be cut.</summary>
    private void Shading(ContentOp op)
    {
        string name = ((PdfName)op.Operands[0]).Encoded;
        foreach (RedactionArea a in _ctx.Areas)
        {
            if (_g.Clip is { } clip && !clip.Meets(a.Rect.Shrunk(Geom.Margin))) continue;
            if (_ctx.Checking) Violation("A shading");
            a.Report.OtherRemoved++;
            Remove();
            return;
        }
        _res.Use("Shading", name);
        Emit(op);
        Keeps();
    }

    /// <summary>
    /// A graphics state may set the font, and its soft mask is a form whose content shapes what shows through: that
    /// content is redacted as a form painted with the current matrix, in a copy of the state. The font is chosen by an
    /// operation of its own instead, so that it goes when all its text went, as any other font does.
    /// </summary>
    private void GraphicsState(ContentOp op)
    {
        string name = ((PdfName)op.Operands[0]).Encoded;
        if (_res.Lookup("ExtGState", name) is not PdfDict state)
        {
            Changed = true;
            return;
        }
        if (_ctx.Reader.Resolve(state.Get("Font")) is PdfArray { Items.Count: 2 } font && _ctx.Reader.Resolve(font.Items[1]) is PdfNumber size)
        {
            state = new PdfDict([.. state.Entries.Where(e => e.Key != "Font")]);
            if (_out is not null)
            {
                name = _res.Add("ExtGState", state);
                op = op with { Operands = [new PdfName(name)] };
                Changed = true;
            }
            var choice = new ContentWriter.FontChoice("", size, font.Items[0]);
            _out?.ChooseFont(choice);
            _g = _g with { Choice = choice, Font = _ctx.Reader.Resolve(font.Items[0]) is PdfDict fd ? _ctx.Fonts.Get(fd) : RedactionFont.Missing, Size = size.Value };
        }
        if (_ctx.Reader.Resolve(state.Get("SMask")) is PdfDict mask && _ctx.Reader.Resolve(mask.Get("G")) is PdfStream group
            && RewriteForm(group, _g.Ctm) is { } copy)
        {
            var newMask = new PdfDict([.. mask.Entries.Where(e => e.Key != "G"), new("G", new PdfOutputRef(copy))]);
            var newState = new PdfDict([.. state.Entries.Where(e => e.Key != "SMask"), new("SMask", newMask)]);
            Emit("gs", new PdfName(_res.Add("ExtGState", newState)));
            return;
        }
        _res.Use("ExtGState", name);
        Emit(op);
    }
}
