namespace Arkki.Pdf;

/// <summary>One property of a <see cref="PdfXmpSchema"/>: a name and its text value.</summary>
public sealed class PdfXmpProperty
{
    internal PdfXmpProperty(string name, string value, string? description)
    {
        Name = name; Value = value; Description = description;
    }

    /// <summary>The property's name inside its schema, without the prefix.</summary>
    public string Name { get; }
    /// <summary>The value, as text.</summary>
    public string Value { get; }
    /// <summary>What the property means, for the schema description a PDF/A file carries; null uses the name.</summary>
    public string? Description { get; }
}
