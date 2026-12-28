namespace Arkki.Pdf;

// Drawing and its tag in one call, so that no tag is left open or forgotten.
public sealed partial class PdfCanvas
{
    /// <summary>
    /// Runs <paramref name="draw"/> with a tag open around it: what it draws is one <paramref name="tag"/> to a screen
    /// reader, such as a label with its value, or a table when it tags the rows and cells itself. The same as
    /// <see cref="BeginTag(PdfTag, string?)"/>, the drawing and <see cref="EndTag"/>, except that the tag is always ended, also when
    /// the drawing throws. In a document that is not tagged it only draws.
    /// </summary>
    /// <param name="tag">What it is.</param>
    /// <param name="draw">Draws it, on this canvas. It ends every tag and artifact scope it begins.</param>
    /// <exception cref="InvalidOperationException">The tag does not belong where it is begun (see <see cref="BeginTag(PdfTag, string?)"/>), or the drawing left a scope open.</exception>
    public void Tag(PdfTag tag, Action draw)
    {
        ArgumentNullException.ThrowIfNull(draw);
        BeginTag(tag);
        Run(draw);
        EndTag();
    }

    /// <summary>
    /// Runs <paramref name="draw"/> with a tag open around it that a screen reader says as <paramref name="alt"/>: a
    /// picture, a chart or a barcode as a <see cref="PdfTag.Figure"/>, told in words.
    /// </summary>
    /// <param name="tag">What it is.</param>
    /// <param name="alt">What a screen reader says instead of the content.</param>
    /// <param name="draw">Draws it, on this canvas. It ends every tag and artifact scope it begins.</param>
    /// <exception cref="InvalidOperationException">The tag does not belong where it is begun (see <see cref="BeginTag(PdfTag, string?)"/>), or the drawing left a scope open.</exception>
    public void Tag(PdfTag tag, string alt, Action draw)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(alt);
        ArgumentNullException.ThrowIfNull(draw);
        BeginTag(tag, alt);
        Run(draw);
        EndTag();
    }

    /// <summary>Draws inside a tag that says more of its content than its kind: a language, a text to read in its place, the scope of a header cell.</summary>
    /// <param name="tag">What it is.</param>
    /// <param name="options">What it says of its content.</param>
    /// <param name="draw">Draws the content.</param>
    public void Tag(PdfTag tag, PdfTagOptions options, Action draw)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(draw);
        BeginTag(tag, options);
        Run(draw);
        EndTag();
    }

    /// <summary>
    /// Runs <paramref name="draw"/> as decoration, which a screen reader passes over, also inside a tag. The same as
    /// <see cref="BeginArtifact"/>, the drawing and <see cref="EndArtifact"/>.
    /// </summary>
    /// <param name="draw">Draws it, on this canvas. It ends every tag and artifact scope it begins.</param>
    /// <exception cref="InvalidOperationException">The drawing left a scope open.</exception>
    public void Artifact(Action draw)
    {
        ArgumentNullException.ThrowIfNull(draw);
        BeginArtifact();
        Run(draw);
        EndArtifact();
    }

    /// <summary>Draws text with its baseline starting at (x, y), as a <paramref name="tag"/> of its own: a paragraph, a heading, a cell.</summary>
    /// <exception cref="InvalidOperationException">The tag does not belong where it is begun (see <see cref="BeginTag(PdfTag, string?)"/>).</exception>
    public void Text(PdfFont font, double size, double x, double y, ReadOnlySpan<char> text, PdfTag tag)
    {
        BeginTag(tag);
        try { Text(font, size, x, y, text); }
        finally { EndTag(); }
    }

    /// <summary>Draws text aligned so that it ends at <paramref name="xRight"/>, as a <paramref name="tag"/> of its own.</summary>
    /// <exception cref="InvalidOperationException">The tag does not belong where it is begun (see <see cref="BeginTag(PdfTag, string?)"/>).</exception>
    public void TextRight(PdfFont font, double size, double xRight, double y, ReadOnlySpan<char> text, PdfTag tag)
    {
        BeginTag(tag);
        try { TextRight(font, size, xRight, y, text); }
        finally { EndTag(); }
    }

    /// <summary>Draws text centred on <paramref name="xCenter"/>, as a <paramref name="tag"/> of its own.</summary>
    /// <exception cref="InvalidOperationException">The tag does not belong where it is begun (see <see cref="BeginTag(PdfTag, string?)"/>).</exception>
    public void TextCentered(PdfFont font, double size, double xCenter, double y, ReadOnlySpan<char> text, PdfTag tag)
    {
        BeginTag(tag);
        try { TextCentered(font, size, xCenter, y, text); }
        finally { EndTag(); }
    }

    /// <summary>Runs the drawing inside the scope opened last. When it throws, that scope and all in it are closed, so the canvas is as it was before.</summary>
    private void Run(Action draw)
    {
        int depth = _scopes.Count - 1, outer = BeginCallback();
        try
        {
            draw();
            EndCallback(outer);
        }
        catch
        {
            _floor = outer;
            while (_scopes.Count > depth)
            {
                if (_scopes[^1].IsArtifact) _artifacts--;
                else _element = _scopes[^1].Around;
                _scopes.RemoveAt(_scopes.Count - 1);
            }
            throw;
        }
    }
}
