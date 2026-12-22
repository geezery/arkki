namespace Arkki.Pdf.Layout;

/// <summary>
/// Why a page ended where it did, as noted by the element that broke on the remainder it hands to the next page. Notes
/// are written by every layout, also by trial layouts, and read only by <see cref="FlowDocument.Diagnose"/>: what goes
/// on to the next page is the remainder that was kept, so its note is the one that counted.
/// </summary>
internal sealed record BreakNote(PageBreakKind Kind, string Step, Element Element, double RoomLeft, double Width, double Page)
{
    /// <summary>What continues on the next page inside <see cref="Element"/>, for a step further in; null when none.</summary>
    public Element? Inner { get; init; }

    /// <summary>The name of what broke when it is part of <see cref="Element"/> and no element of its own, such as a table's row.</summary>
    public string? Name { get; init; }

    /// <summary>The height what moved whole takes, when the element that noted it knows; otherwise it is measured.</summary>
    public double? Needed { get; init; }

    /// <summary>A short name of an element for a report: its kind and the start of its text.</summary>
    public static string Describe(Element e) => e switch
    {
        TextBlock t => $"text \"{Clip(t.Text)}\"",
        Table t => $"table of {t.RowCount} rows" + (t.Header is { Length: > 0 } h && h[0] is TextBlock first ? $" (\"{Clip(first.Text)}\" …)" : ""),
        Column c => $"column of {c.Children.Count} elements",
        Row => "row",
        Box b => $"box around {Describe(b.Child)}",
        KeepTogether k => $"kept together: {Describe(k.Child)}",
        KeepWithNext k => $"kept with the next: {Describe(k.Child)}",
        ImageBox => "image",
        BarcodeBox => "barcode",
        ListBlock l => $"list of {l.Items.Count} items",
        PageBreak => "page break",
        Spacer => "space",
        _ => e.GetType().Name,
    };

    private static string Clip(string text)
    {
        string line = text.ReplaceLineEndings(" ");
        return line.Length <= 40 ? line : line[..39] + "…";
    }
}
