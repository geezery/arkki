namespace Arkki.Pdf.Reading;

/// <summary>How viewers are asked to treat an annotation. The values are those of the PDF standard (ISO 32000-2, 12.5.3).</summary>
[Flags]
public enum PdfAnnotationFlags
{
    /// <summary>Nothing special. Such an annotation is shown on screen but not printed.</summary>
    None = 0,
    /// <summary>Not shown when the viewer does not know the annotation's kind.</summary>
    Invisible = 1,
    /// <summary>Neither shown nor printed.</summary>
    Hidden = 2,
    /// <summary>Printed with the page.</summary>
    Print = 4,
    /// <summary>Keeps its size when the page is zoomed.</summary>
    NoZoom = 8,
    /// <summary>Stays upright when the page is turned.</summary>
    NoRotate = 16,
    /// <summary>Not shown on screen, though it may be printed.</summary>
    NoView = 32,
    /// <summary>The user may not change it.</summary>
    ReadOnly = 64,
    /// <summary>It may not be moved or deleted.</summary>
    Locked = 128,
    /// <summary><see cref="NoView"/> is turned round while the pointer is over it.</summary>
    ToggleNoView = 256,
    /// <summary>Its text may not be changed.</summary>
    LockedContents = 512,
}
