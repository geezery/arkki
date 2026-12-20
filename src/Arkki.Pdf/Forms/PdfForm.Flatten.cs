namespace Arkki.Pdf;

public sealed partial class PdfForm
{
    // Imported fields whose name another file's field already had: not in Fields, but still in their file.
    private readonly List<PdfFormField> _shadowed = [];
    // Imported fields taken out of the form by Flatten: drawn into their pages when the document is saved.
    private readonly List<PdfFormField> _flattened = [];

    /// <summary>
    /// Flattens the form: every field becomes ordinary page content showing what the field shows now, and leaves the
    /// form, so the saved file is a finished paper with nothing to edit. Fill the fields first.
    /// <para>Signature fields stay: an empty one is still there to be signed after flattening. To flatten one too,
    /// name it in <see cref="Flatten(string[])"/>.</para>
    /// <para>A field that is hidden, or shown only in print, is removed without being drawn. A text or choice field
    /// without an appearance gets one first. Fields of every imported file are flattened, also those whose name
    /// another file's field already had. Fields added or imported after the call are not affected.</para>
    /// </summary>
    public void Flatten()
    {
        foreach (PdfFormField f in _fields.Where(f => f.Kind != PdfFieldKind.Signature).ToList()) Take(f);
        _flattened.AddRange(_shadowed.Where(f => f.Kind != PdfFieldKind.Signature));
        _shadowed.RemoveAll(f => f.Kind != PdfFieldKind.Signature);
    }

    /// <summary>
    /// Flattens the fields with these full names and leaves the others as fields; see <see cref="Flatten()"/>.
    /// <para>A signature field named here is flattened like any other: an empty one leaves its box on the page, a
    /// signed one leaves the picture of its signature. That picture is not a signature any more. (Saving an opened
    /// document writes a new file, which ends the validity of the signatures it had in any case.)</para>
    /// </summary>
    /// <exception cref="KeyNotFoundException">The form has no field with one of the names; nothing is flattened then.</exception>
    public void Flatten(params string[] names)
    {
        ArgumentNullException.ThrowIfNull(names);
        if (names.Any(n => n is null)) throw new ArgumentException("A name is null.", nameof(names));
        // Every name is looked up before anything changes.
        foreach (PdfFormField f in names.Distinct().Select(n => this[n]).ToList())
        {
            Take(f);
            _flattened.AddRange(_shadowed.Where(s => s.Name == f.Name));
            _shadowed.RemoveAll(s => s.Name == f.Name);
        }
    }

    private void Take(PdfFormField f)
    {
        _fields.Remove(f);
        if (f.Reader is not null) _flattened.Add(f);
        if (f.Created is { } annotation) annotation.Flattened = _flattenedCreated = true;
        if (f.Group is { } group) group.Flattened = _flattenedCreated = true;
    }

    /// <summary>True once a field was flattened: saving then draws fields into their pages.</summary>
    internal bool HasFlattened => _flattenedCreated || _flattened.Count > 0;

    private bool _flattenedCreated;

    /// <summary>The imported fields to draw into their pages and leave out of the saved form.</summary>
    internal IReadOnlyList<PdfFormField> FlattenedImports => _flattened;
}
