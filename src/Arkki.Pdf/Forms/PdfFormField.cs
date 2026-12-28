using Arkki.Pdf.Reading;

namespace Arkki.Pdf;

/// <summary>A form field (AcroForm) by its fully qualified name, such as "customer.name".</summary>
public sealed class PdfFormField
{
    internal PdfFormField(string name, PdfFieldKind kind, string? value, bool readOnly, IReadOnlyList<string> options)
    {
        Name = name; Kind = kind; Value = value; ReadOnly = readOnly; Options = options;
    }

    /// <summary>The field's full name, with parent names joined by dots ("customer.email").</summary>
    public string Name { get; }
    /// <summary>What kind of field it is.</summary>
    public PdfFieldKind Kind { get; }

    /// <summary>
    /// The value: the text of a text field, the value the form stores for the chosen option (it can differ from the text
    /// in <see cref="Options"/>), the export value of the chosen button ("Yes", or "Off" when a check box is not
    /// checked), null when the field has none.
    /// </summary>
    public string? Value { get; internal set; }

    /// <summary>True for a check box or radio button that is on.</summary>
    public bool IsChecked => Kind is PdfFieldKind.CheckBox or PdfFieldKind.RadioButton && Value is not null && Value != "Off";

    /// <summary>
    /// The chosen values: every chosen option of a list box that allows several, otherwise <see cref="Value"/> alone,
    /// and nothing when the field has no value.
    /// </summary>
    public IReadOnlyList<string> Values => Selected ?? (Value is null ? [] : [Value]);

    /// <summary>True when the form does not let a user change the field.</summary>
    public bool ReadOnly { get; internal set; }

    /// <summary>
    /// True for a field that must be filled before the form is sent. A screen reader says so with the field's name, which
    /// an asterisk in a label does not do; false by default. Nothing is drawn for it, so say it in the label too. A field
    /// of an opened file tells what the file says, which cannot be changed.
    /// </summary>
    /// <exception cref="InvalidOperationException">The field came with an opened file.</exception>
    public bool Required
    {
        get => _required;
        set
        {
            if (Reader is not null) throw new InvalidOperationException($"Field '{Name}' came with an opened file and is required or not as it is there.");
            _required = value;
            if (Created is FieldAnnotation created) created.Required = value;
            if (Group is { } group) group.Required = value;
        }
    }
    private bool _required;

    /// <summary>Whether an opened file says the field must be filled.</summary>
    internal bool ReadRequired { init => _required = value; }

    /// <summary>The choices of a choice field as the reader sees them, or the export values of a radio group's buttons.</summary>
    public IReadOnlyList<string> Options { get; }

    /// <summary>True for a choice field that is a combo box (a drop-down list); false for a list box and other kinds.</summary>
    public bool IsComboBox { get; internal init; }

    /// <summary>True for a combo box that also takes text that is not among its options.</summary>
    public bool IsEditable { get; internal init; }

    /// <summary>True for a list box in which several options can be chosen at once.</summary>
    public bool IsMultiSelect { get; internal init; }

    /// <summary>
    /// What a screen reader says for the field, such as "Your e-mail address", and most viewers show when the pointer
    /// rests on it; null (the default) for none. A radio group has one description for all its buttons. A field of an
    /// opened file tells the description it has, which cannot be changed.
    /// </summary>
    /// <exception cref="InvalidOperationException">The field came with an opened file.</exception>
    public string? Description
    {
        get => _description;
        set
        {
            if (Reader is not null) throw new InvalidOperationException($"Field '{Name}' came with an opened file and keeps the description it has there.");
            _description = value = string.IsNullOrWhiteSpace(value) ? null : value;
            if (Created is FieldAnnotation created) created.Description = value;
            if (Group is { } group) group.Description = value;
        }
    }
    private string? _description;

    /// <summary>The description an opened file gives the field.</summary>
    internal string? ReadDescription { init => _description = value; }

    // A choice field's values as the form stores them, one per option; null when they are the options themselves.
    internal IReadOnlyList<string>? Exports { get; init; }
    internal IReadOnlyList<string>? Selected { get; set; }
    internal RadioGroup? Group { get; init; }

    // Where an imported field lives; null for a field created in this document.
    internal PdfReader? Reader { get; init; }
    internal int ObjectNumber { get; init; }
    internal IReadOnlyList<int> Widgets { get; init; } = [];
    internal double FontSize { get; init; }
    internal bool Multiline { get; init; }
    internal bool Edited { get; set; }
    // Why the file does not let the field change (a signature locked it), when it is filled as an update of that file.
    internal string? Locked { get; set; }
    internal PageAnnotation? Created { get; init; }

    /// <summary>The field's name, kind and value, for debugging.</summary>
    public override string ToString() => $"{Name} ({Kind}) = {Value}";
}
