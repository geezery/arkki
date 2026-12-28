using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Redaction;

/// <summary>
/// Rewrites one content stream (a page's, or a form's for one painting of it) without what lies in the page's marked
/// areas: glyphs (<c>.Text.cs</c>), paths (<c>.Paths.cs</c>), and images, forms, shadings and states
/// (<c>.XObjects.cs</c>). It follows the graphics state as ISO 32000-2 defines it, and writes every operation back from
/// the values it understood, so the new stream means exactly what the redactor saw. When it only checks a page that
/// was redacted, it writes nothing and throws at the first thing still in an area.
/// <para>A stream it cannot follow exactly is refused, never guessed at: an operator with operands it does not take,
/// text shown outside a text object, a text object inside another, or a path interrupted by what may not interrupt it.</para>
/// </summary>
internal sealed partial class ContentRewriter
{
    /// <summary>The graphics state the rewriting follows; text state parameters belong to it, as q and Q save them.</summary>
    private sealed record GState(Affine Ctm, RedactionFont? Font, double Size, double CharSpace, double WordSpace, double Scale,
        double Leading, double Rise, bool FillPattern, bool StrokePattern, Rect? Clip, string? FillPatternName = null, string? StrokePatternName = null,
        ContentWriter.FontChoice? Choice = null);

    /// <summary>Patterns something was painted with; a pattern chosen and never painted with leaves the file.</summary>
    private readonly HashSet<string> _painted = [];

    private readonly RedactionContext _ctx;
    private readonly ResourceBuilder _res;
    private readonly ContentWriter? _out;
    private readonly List<GState> _saved = [];
    private readonly List<ContentWriter.Opening?> _marked = [];
    private GState _g;

    public ContentRewriter(RedactionContext ctx, PdfDict? resources, Affine ctm)
        : this(ctx, resources, new GState(ctm, null, 0, 0, 0, 1, 0, 0, false, false, null)) { }

    // True for a form that is painted inside a marked-content sequence of what paints it.
    private readonly bool _withinMarked;

    private ContentRewriter(RedactionContext ctx, PdfDict? resources, GState state, bool withinMarked = false)
    {
        _ctx = ctx;
        _withinMarked = withinMarked;
        _res = new ResourceBuilder(ctx.Reader, resources);
        _out = ctx.Checking ? null : new ContentWriter();
        _g = state;
    }

    /// <summary>True when the new stream differs from the old in meaning: something was removed or cut.</summary>
    public bool Changed { get; private set; }

    /// <summary>True when content in an area was removed; a marked-content sequence around it loses its text equivalents.</summary>
    public bool Lost { get; private set; }

    /// <summary>States the stream saved and did not restore: the page's frame restores them before it paints the boxes.</summary>
    public int OpenStates => _saved.Count;

    public ResourceBuilder Resources => _res;

    public void Run(byte[] content)
    {
        var tokens = new ContentTokenizer(content, _ctx.Reader.Options.MaxNestingDepth, NamedSpaceComponents);
        while (tokens.Next(out ContentOp op)) Operation(op);
        if (_path.Count > 0 || _pathOps.Count > 0) Changed = true; // a path never painted paints nothing
        foreach (ContentWriter.Opening? open in _marked) Close(open);
    }

    /// <summary>
    /// The new stream; the marked-content sequences that lost content open without their text. Call it before
    /// <see cref="ResourceBuilder.Build"/>: only then is it known which properties and patterns are used.
    /// </summary>
    public byte[] ToArray() => _out!.ToArray(Opening, _painted.Contains, FontOf);

    private string? _standIn;
    private readonly Dictionary<PdfValue, string> _stateFonts = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// The font a choice is written with. A font all of whose text went leaves the file, since a subset made for the
    /// removed words tells their letters; its size still counts for the gap they leave, so Helvetica stands in for it.
    /// </summary>
    private string FontOf(ContentWriter.FontChoice choice)
    {
        if (!choice.Used)
            return _standIn ??= _res.Add("Font", new PdfDict([new("Type", new PdfName("Font")), new("Subtype", new PdfName("Type1")), new("BaseFont", new PdfName("Helvetica"))]));
        if (choice.Font is { } font) return _stateFonts.TryGetValue(font, out string? name) ? name : _stateFonts[font] = _res.Add("Font", font);
        _res.Use("Font", choice.Name);
        return choice.Name;
    }

    /// <summary>Notes that something was painted with the current fill or stroke pattern.</summary>
    private void Painted(bool fill, bool stroke)
    {
        if (fill && _g.FillPattern && _g.FillPatternName is { } f && _painted.Add(f)) _res.Use("Pattern", f);
        if (stroke && _g.StrokePattern && _g.StrokePatternName is { } s && _painted.Add(s)) _res.Use("Pattern", s);
    }

    private void Operation(ContentOp op)
    {
        if (op.Name == "BI")
        {
            EndPathCheck("an inline image");
            InlineImage(op);
            return;
        }
        if (!ContentOperators.Known.Contains(op.Name))
        {
            // An operator no version of PDF defines does nothing in a viewer; it goes, with any text in its operands.
            Changed = true;
            return;
        }
        if (!ContentOperators.Fits(op.Name, op.Operands))
            throw new InvalidDataException($"A content stream uses '{op.Name}' with operands it does not take, so what it draws is not certain.");
        List<PdfValue> o = op.Operands;
        double N(int i) => ((PdfNumber)o[i]).Value;
        switch (op.Name)
        {
            case "m" or "l" or "c" or "v" or "y" or "h" or "re":
                PathConstruction(op);
                return;
            case "S" or "s" or "f" or "F" or "f*" or "B" or "B*" or "b" or "b*" or "n":
                Paint(op);
                return;
            case "W" or "W*":
                _pendingClip = op.Name;
                return;
        }
        // Inside a path only painting state may change: anything else would be written before the path's own
        // operators, which wait for its painting, and would mean something else there.
        if (_pathOps.Count > 0 && op.Name is "q" or "Q" or "cm" or "BT" or "ET" or "Do" or "sh" or "BDC" or "BMC" or "EMC" or "Tj" or "TJ" or "'" or "\"" or "gs")
            throw new InvalidDataException($"A path is interrupted by '{op.Name}' before it is painted, which viewers read in different ways.");
        switch (op.Name)
        {
            case "q":
                if (_saved.Count >= ReaderLimits.SavedStates) throw new InvalidDataException("A content stream saves the graphics state deeper than any page does.");
                _saved.Add(_g);
                Emit(op);
                break;
            case "Q":
                if (_saved.Count == 0)
                {
                    Changed = true; // restores nothing in a viewer; written, it would restore the frame's state
                    break;
                }
                _g = _saved[^1];
                _saved.RemoveAt(_saved.Count - 1);
                Emit(op);
                break;
            case "cm":
                _g = _g with { Ctm = new Affine(N(0), N(1), N(2), N(3), N(4), N(5)).Then(_g.Ctm) };
                Emit(op);
                break;
            case "BT":
                if (_inText) throw new InvalidDataException("A content stream begins a text object inside another.");
                _inText = true;
                _tm = _tlm = Affine.Identity;
                _uncertain = _lineUnknown = false;
                Emit(op);
                break;
            case "ET":
                if (!_inText) { Changed = true; break; }
                _inText = false;
                Emit(op);
                break;
            case "Tf":
                string fontName = ((PdfName)o[0]).Encoded;
                var choice = new ContentWriter.FontChoice(fontName, (PdfNumber)o[1]);
                _out?.ChooseFont(choice);
                _g = _g with { Choice = choice, Font = _res.Lookup("Font", fontName) is PdfDict fd ? _ctx.Fonts.Get(fd) : RedactionFont.Missing, Size = N(1) };
                break;
            case "Tc": _g = _g with { CharSpace = N(0) }; Emit(op); break;
            case "Tw": _g = _g with { WordSpace = N(0) }; Emit(op); break;
            case "Tz": _g = _g with { Scale = N(0) / 100 }; Emit(op); break;
            case "TL": _g = _g with { Leading = N(0) }; Emit(op); break;
            case "Ts": _g = _g with { Rise = N(0) }; Emit(op); break;
            case "Td": MoveLine(N(0), N(1)); Emit(op); break;
            case "TD": _g = _g with { Leading = -N(1) }; MoveLine(N(0), N(1)); Emit(op); break;
            case "T*": MoveLine(0, -_g.Leading); Emit(op); break;
            case "Tm":
                _tm = _tlm = new Affine(N(0), N(1), N(2), N(3), N(4), N(5));
                _uncertain = _lineUnknown = false;
                Emit(op);
                break;
            case "Tj" or "TJ" or "'" or "\"":
                ShowText(op);
                break;
            case "Do": XObject(op); break;
            case "sh": Shading(op); break;
            case "gs": GraphicsState(op); break;
            case "cs" or "CS":
                string space = ((PdfName)o[0]).Encoded;
                bool pattern = space == "Pattern" || IsPatternSpace(space);
                if (space is not ("DeviceGray" or "DeviceRGB" or "DeviceCMYK" or "Pattern")) _res.Use("ColorSpace", space);
                _g = op.Name == "cs" ? _g with { FillPattern = pattern } : _g with { StrokePattern = pattern };
                Emit(op);
                break;
            case "scn" or "SCN":
                if (o[^1] is PdfName patternName)
                {
                    _g = op.Name == "scn" ? _g with { FillPattern = true, FillPatternName = patternName.Encoded }
                        : _g with { StrokePattern = true, StrokePatternName = patternName.Encoded };
                    _out?.ChoosePattern(op.Name, o, patternName.Encoded);
                }
                else Emit(op);
                break;
            case "g" or "rg" or "k": _g = _g with { FillPattern = false }; Emit(op); break;
            case "G" or "RG" or "K": _g = _g with { StrokePattern = false }; Emit(op); break;
            case "BMC":
                _marked.Add(null);
                Emit(op);
                break;
            case "BDC":
                // Named properties are marked used when the stream is written, and only if the sequence kept its content.
                ContentWriter.Opening? opening = _out?.Open((PdfName)o[0], o[1], MarkOf(o[1]));
                // Properties written here in the content are words too: a marked text among them goes as one on the page does.
                if (o[1] is PdfDict own && _ctx.Texts is { Any: true } marked && MarkedContentTexts.Holds(own, marked))
                {
                    Changed = true;
                    if (opening is not null) opening.Lost = true;
                }
                _marked.Add(opening);
                break;
            case "EMC":
                if (_marked.Count == 0) { Changed = true; break; }
                Close(_marked[^1]);
                _marked.RemoveAt(_marked.Count - 1);
                Emit(op);
                break;
            case "DP":
                Changed = true; // a marked point draws nothing, and its properties could repeat what was removed
                break;
            default:
                Emit(op); // line style, colour, rendering intent, flatness, compatibility sections, Type 3 glyph metrics
                break;
        }
    }

    private void Emit(ContentOp op) => _out?.Op(op.Name, op.Operands);

    private void Emit(string name, params PdfValue[] operands) => _out?.Op(name, operands);

    /// <summary>Content in an area went: every marked-content sequence around it loses its text equivalents.</summary>
    private void Remove()
    {
        Changed = true;
        Lost = true;
        foreach (ContentWriter.Opening? o in _marked) if (o is not null) o.Lost = true;
    }

    /// <summary>Something that paints stays: every marked-content sequence around it has content.</summary>
    private void Keeps()
    {
        Paints = true;
        for (int i = _marked.Count - 1; i >= 0 && _marked[i] is not { Paints: true }; i--) if (_marked[i] is { } o) o.Paints = true;
    }

    /// <summary>True when something the stream paints stays.</summary>
    public bool Paints { get; private set; }

    /// <summary>What became of each numbered sequence, for the structure tree.</summary>
    public Dictionary<int, (bool Lost, bool Paints)> Sequences { get; } = [];

    /// <summary>Takes over what became of the sequences of a form whose marked content is numbered with this content's own.</summary>
    private void Note(Dictionary<int, (bool Lost, bool Paints)> sequences)
    {
        foreach (var (mark, state) in sequences)
        {
            var before = Sequences.GetValueOrDefault(mark);
            Sequences[mark] = (before.Lost || state.Lost, before.Paints || state.Paints);
        }
    }

    private int? MarkOf(PdfValue properties) =>
        (properties as PdfDict ?? (properties is PdfName n ? _res.Lookup("Properties", n.Encoded) as PdfDict : null))?.Get("MCID") is { } id && _ctx.Reader.Resolve(id) is PdfNumber mark ? mark.IntValue : null;

    private void Close(ContentWriter.Opening? o)
    {
        if (o?.Mark is not { } mark) return;
        var before = Sequences.GetValueOrDefault(mark);
        Sequences[mark] = (before.Lost || o.Lost, before.Paints || o.Paints);
    }

    /// <summary>In a check, anything still in an area fails the redaction.</summary>
    private void Violation(string what) => throw new RedactionCheckException($"{what} is still in a redacted area.");

    /// <summary>
    /// The properties a sequence opens with. One that lost content opens with none: its /ActualText, /Alt and /E
    /// repeat the removed text, and any other entry could too. In a file with tags its number stays, unless nothing it
    /// painted is left. An optional content group is left as it is: it says whether the content shows.
    /// </summary>
    private PdfValue Opening(ContentWriter.Opening o)
    {
        bool lost = o.Lost || o.Properties is PdfDict d && !ReferenceEquals(_ctx.Output!.Filter.Clean(d), d);
        if (!lost || o.Tag.Encoded == "OC")
        {
            if (o.Properties is PdfName used) _res.Use("Properties", used.Encoded);
            return o.Properties;
        }
        return o.Mark is { } mark && (o.Paints || !o.Lost) && _ctx.Reader.Structure is not null
            ? new PdfDict([new("MCID", new PdfNumber(mark.ToString(System.Globalization.CultureInfo.InvariantCulture)))]) : new PdfDict([]);
    }

    private bool IsPatternSpace(string name) =>
        _res.Lookup("ColorSpace", name) is PdfArray { Items.Count: > 0 } a && _ctx.Reader.Resolve(a.Items[0]) is PdfName { Encoded: "Pattern" };

    /// <summary>How many components a colour space named in the resources has, for an inline image's length.</summary>
    private int? NamedSpaceComponents(string name)
    {
        PdfValue? space = _res.Lookup("ColorSpace", name);
        if (space is PdfName n) return n.Encoded switch { "DeviceGray" => 1, "DeviceRGB" => 3, "DeviceCMYK" => 4, _ => null };
        if (space is not PdfArray { Items.Count: > 0 } a || _ctx.Reader.Resolve(a.Items[0]) is not PdfName kind) return null;
        return kind.Encoded switch
        {
            "Indexed" or "Separation" or "CalGray" => 1,
            "CalRGB" or "Lab" => 3,
            "ICCBased" when a.Items.Count > 1 && _ctx.Reader.Resolve(a.Items[1]) is PdfStream icc && _ctx.Reader.Resolve(icc.Get("N")) is PdfNumber nn => nn.IntValue,
            "DeviceN" when a.Items.Count > 1 && _ctx.Reader.Resolve(a.Items[1]) is PdfArray names => names.Items.Count,
            _ => null,
        };
    }
}
