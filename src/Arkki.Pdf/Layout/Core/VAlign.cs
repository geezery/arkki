namespace Arkki.Pdf.Layout;

/// <summary>Vertical alignment of content that is shorter than the space it sits in, such as a table's row.</summary>
public enum VAlign
{
    /// <summary>At the top of the space.</summary>
    Top,
    /// <summary>Centred between the top and the bottom of the space.</summary>
    Middle,
    /// <summary>At the bottom of the space.</summary>
    Bottom,
}

internal static class VAlignExtensions
{
    /// <summary>How far down content moves when <paramref name="free"/> points of its row are unused.</summary>
    public static double Offset(this VAlign align, double free) => align switch
    {
        VAlign.Middle when free > 0 => free / 2,
        VAlign.Bottom when free > 0 => free,
        _ => 0,
    };

    public static VAlign Checked(this VAlign align, string name) =>
        Enum.IsDefined(align) ? align : throw new ArgumentOutOfRangeException(name, align, "Pass VAlign.Top, VAlign.Middle or VAlign.Bottom.");
}
