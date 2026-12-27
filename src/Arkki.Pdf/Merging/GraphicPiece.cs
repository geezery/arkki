using Arkki.Pdf.Internal;

namespace Arkki.Pdf;

/// <summary>
/// An object of a <see cref="PdfGraphic"/>, ready to be written: its bytes with the references left out, and where each
/// reference goes. The numbers of the objects are known only when a document is saved, so they are filled in then. A
/// target from 0 on is another piece, and one below 0 a font or an image: -1 is the first.
/// </summary>
internal sealed record GraphicPiece(byte[] Head, (int At, int Target)[] Refs, byte[]? Stream)
{
    /// <summary>Puts a piece together.</summary>
    internal sealed class Builder
    {
        private readonly List<(int, int)> _refs = [];

        public ByteBuf Out { get; } = new(256);

        public Builder Ascii(string text)
        {
            Out.Ascii(text);
            return this;
        }

        public Builder Ref(int target)
        {
            _refs.Add((Out.Length, target));
            return this;
        }

        public GraphicPiece Build(byte[]? stream = null) => new(Out.Span.ToArray(), [.. _refs], stream);
    }
}
