namespace Arkki.Pdf.Layout;

/// <summary>
/// An empty signature field, as wide as its place, with its label above: a box that marks where a signature goes. Sign it
/// with <c>PdfSigner</c> of the Arkki.Pdf.Signing package by giving the field's name, or leave it for the reader to
/// sign in a viewer.
/// <code>new SignatureField("buyer") { Label = new TextBlock("Signature of the buyer", body) }</code>
/// </summary>
/// <param name="name">The field's name in the form.</param>
public sealed class SignatureField(string name) : FieldElement(name)
{
    private readonly double _height = 44;

    /// <summary>The height of the field without its label, in points; 44 by default.</summary>
    public double Height { get => _height; init => _height = Length(value, nameof(Height)); }

    internal override double BoxHeight => Height;

    internal override PdfFormField Make(PdfPage page, double x, double y, double width) => page.AddSignatureField(Name, x, y, width, Height);
}
