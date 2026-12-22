namespace Arkki.Pdf;

/// <summary>The kind of a form field.</summary>
public enum PdfFieldKind
{
    /// <summary>A text field.</summary>
    Text,
    /// <summary>A check box.</summary>
    CheckBox,
    /// <summary>A group of radio buttons; the value is the chosen option.</summary>
    RadioButton,
    /// <summary>A list or combo box.</summary>
    Choice,
    /// <summary>A button with no value.</summary>
    PushButton,
    /// <summary>A signature field.</summary>
    Signature,
    /// <summary>A field type Arkki does not know.</summary>
    Unknown,
}
