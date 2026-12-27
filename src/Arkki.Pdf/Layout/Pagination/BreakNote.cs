namespace Arkki.Pdf.Layout;

/// <summary>
/// Why a page ended where it did, as noted by the element that broke on the <see cref="LayoutResult"/> it returns.
/// Every layout writes notes, trial layouts too, and only <see cref="FlowDocument.Diagnose"/> reads them: the result a
/// page was made from carries the notes that counted. A note is therefore no more than the elements and the numbers
/// at hand; the words, and the heights that take another layout to know, are made in <see cref="ToStep"/>.
/// </summary>
/// <param name="Kind">What happened.</param>
/// <param name="Container">The element that broke, or whose child, row or line the break fell at.</param>
/// <param name="Index">Which child, row or line of the container it is, from 0.</param>
/// <param name="Count">How many the container has.</param>
/// <param name="RoomLeft">The room left on the page where it stood, in points.</param>
internal sealed record BreakNote(PageBreakKind Kind, Element Container, int Index, int Count, double RoomLeft)
{
    /// <summary>The element the note is about; null when that is a row or a line of <see cref="Container"/>.</summary>
    public Element? Element { get; init; }

    /// <summary>The next note further in, when the break has more to tell; null at the innermost.</summary>
    public BreakNote? Inner { get; init; }

    /// <summary>The width the element or the table was laid out in, for measuring the height it needs.</summary>
    public double Width { get; init; }

    /// <summary>The height an empty page offers it; infinite when it is not known or measuring would mislead.</summary>
    public double Page { get; init; } = double.PositiveInfinity;

    /// <summary>For a paragraph: the first of its lines on this page, from 0.</summary>
    public int FirstLine { get; init; }

    /// <summary>For a keep given up: true when it was a keep with what follows, false when it was to stay whole.</summary>
    public bool WithNext { get; init; }

    /// <summary>The note in words, for a report.</summary>
    public PageBreakStep ToStep()
    {
        string element = Element is not null ? Describe(Element) : Container is Table ? $"row {Index + 1} of {Count}" : $"line {Index + 1} of {Count}";
        string detail = Element is null ? $"in {Describe(Container)}"
            : ReferenceEquals(Element, Container) ? "taller than a page"
            : Container switch
            {
                Column { IsList: true } => $"item {Index + 1} of {Count} in a list",
                Column => $"element {Index + 1} of {Count} in a column",
                Row => $"cell {Index + 1} of {Count} in a row",
                _ => $"cell {Index + 1} of {Count} in the row",
            };
        bool lines = Container is TextBlock;
        return new PageBreakStep(Kind, element, detail, RoomLeft, Needed(), WithNext)
        {
            LeavesOrphan = lines && FirstLine == 0 && Index == 1,
            LeavesWidow = lines && Count - Index == 1,
        };
    }

    /// <summary>The height of what moved whole, or was to stay whole; null when it is neither or cannot be told.</summary>
    private double? Needed()
    {
        if (!double.IsFinite(Page) || WithNext) return null;
        return Kind switch
        {
            PageBreakKind.MovedWhole or PageBreakKind.KeepGivenUp when Element is null => (Container as Table)?.RowHeight(Index, Width, Page),
            PageBreakKind.MovedWhole => Element!.Layout(Width, Page, Page).Fragment?.Height,
            PageBreakKind.KeepGivenUp => Element!.Layout(Width, double.PositiveInfinity, double.PositiveInfinity).Fragment?.Height,
            _ => null,
        };
    }

    /// <summary>A short name of an element for a report: its kind and the start of its text.</summary>
    public static string Describe(Element e) => e switch
    {
        TextBlock t => $"text \"{Clip(t)}\"",
        Table t => $"table of {t.RowCount} rows" + (t.Header is { Length: > 0 } h && h[0] is TextBlock first ? $" (\"{Clip(first)}\" …)" : ""),
        Column { IsList: true } c => $"list of {c.Count} items",
        Column c => $"column of {c.Count} elements",
        Row => "row",
        Box b => $"box around {Describe(b.Child)}",
        Spaced s => Describe(s.Child),
        Directed d => Describe(d.Child),
        KeepTogether k => $"kept together: {Describe(k.Child)}",
        KeepWithNext k => $"kept with the next: {Describe(k.Child)}",
        ImageBox => "image",
        BarcodeBox => "barcode",
        FieldElement f => $"field \"{f.Name}\"",
        ListBlock l => $"list of {l.Items.Count} items",
        ListBlock.Item i => Describe(i.Body),
        DecimalCell d => Describe(d.Original),
        ColumnSpan s => Describe(s.Content),
        RowSpan s => Describe(s.Content),
        CellFill f => Describe(f.Content),
        PageBreak => "page break",
        Spacer => "space",
        _ => e.GetType().Name,
    };

    private const int MaxName = 40;

    // Reads no more of the text than the name shows: a paragraph can be as long as a book. A line ending is at most two
    // characters and becomes one space, so twice the length and a little more is always enough.
    private static string Clip(TextBlock block)
    {
        const int Enough = 2 * MaxName + 2;
        var start = new System.Text.StringBuilder(Enough);
        foreach (TextSpan span in block.Spans)
        {
            start.Append(span.Text, 0, Math.Min(span.Text.Length, Enough - start.Length));
            if (start.Length == Enough) break;
        }
        string line = start.ToString().ReplaceLineEndings(" ");
        return line.Length <= MaxName ? line : line[..(MaxName - 1)] + "…";
    }
}
