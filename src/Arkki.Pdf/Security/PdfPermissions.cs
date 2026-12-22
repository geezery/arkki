namespace Arkki.Pdf;

/// <summary>What a reader of an encrypted document may do without the owner password.</summary>
[Flags]
public enum PdfPermissions
{
    /// <summary>No permissions.</summary>
    None = 0,
    /// <summary>Print.</summary>
    Print = 1 << 2,
    /// <summary>Change the content.</summary>
    Modify = 1 << 3,
    /// <summary>Copy text and images.</summary>
    Copy = 1 << 4,
    /// <summary>Add comments and fill forms.</summary>
    Annotate = 1 << 5,
    /// <summary>Fill forms.</summary>
    FillForms = 1 << 8,
    /// <summary>Extract content for accessibility tools.</summary>
    ExtractForAccessibility = 1 << 9,
    /// <summary>Insert, rotate and delete pages.</summary>
    Assemble = 1 << 10,
    /// <summary>Print at full quality.</summary>
    PrintHighQuality = 1 << 11,
    /// <summary>Everything.</summary>
    All = Print | Modify | Copy | Annotate | FillForms | ExtractForAccessibility | Assemble | PrintHighQuality,
}
