using Arkki.Pdf.Internal;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf;

public sealed partial class PdfForm
{
    /// <summary>
    /// Fills the form of an existing file by appending to it (an incremental update): every byte the file had stays
    /// as it was, so the signatures in it stay valid. This is how the next party fills a contract that was certified
    /// with form filling allowed, before signing it in turn. <see cref="PdfDocument.Open(byte[], string?)"/> followed
    /// by a save writes a new file instead, which ends the validity of every signature.
    /// <para><paramref name="fill"/> gets the file's form and sets values with <see cref="SetValue"/>,
    /// <see cref="SetChecked"/> and <see cref="SetValues"/>. A field the file's signatures do not let change refuses
    /// with <see cref="InvalidOperationException"/>: every field when a certification allows no changes, and the
    /// fields a signature has locked. A signature that is no certification and locks nothing allows filling; it then
    /// no longer covers the whole file, as after any later signature.</para>
    /// </summary>
    /// <param name="pdf">The file's bytes; they are not changed.</param>
    /// <param name="fill">Sets the values.</param>
    /// <returns>The file with the update appended, or <paramref name="pdf"/> itself when no value was set.</returns>
    /// <exception cref="InvalidDataException">The data is not a PDF file, or is too damaged to be appended to.</exception>
    /// <exception cref="NotSupportedException">The file is encrypted, or its form is an XFA form.</exception>
    /// <exception cref="InvalidOperationException">A field is locked, or <paramref name="fill"/> flattened fields, which an update cannot do.</exception>
    public static byte[] Fill(byte[] pdf, Action<PdfForm> fill)
    {
        ArgumentNullException.ThrowIfNull(pdf);
        ArgumentNullException.ThrowIfNull(fill);
        PdfReader reader;
        try { reader = PdfReader.Open(pdf); }
        catch (PdfPasswordException e) { throw new NotSupportedException("Filling an encrypted PDF as an update of the file is not supported.", e); }
        if (reader.IsEncrypted) throw new NotSupportedException("Filling an encrypted PDF as an update of the file is not supported.");

        IReadOnlyList<PdfFormField> fields = reader.GetFormFields();
        FormLocks locks = FormLocks.Read(reader);
        foreach (PdfFormField f in fields) f.Locked = locks.For(f.Name);
        var form = new PdfForm();
        form.AddRange(fields);

        fill(form);
        if (form.HasFlattened)
            throw new InvalidOperationException("Flattening rewrites the pages, which an update of a file cannot do: open the file with PdfDocument.Open to flatten it.");
        if (!form.EditedImports.Any()) return pdf;
        // An XFA form keeps a second copy of every value in XML, and a viewer that reads XFA shows that copy.
        if (reader.AcroForm?.Get("XFA") is not (null or PdfNull))
            throw new NotSupportedException("The form is an XFA form, which Arkki does not fill: the values would differ from the form's XML.");

        var update = new IncrementalUpdate(reader, pdf);
        // Replaced fields and widgets keep their numbers; the update's own order is by number, not by this dictionary's.
        var appearances = new UpdateAppearances(update) { FieldFace = form.FieldFont };
        foreach (var ((_, number), value) in form.BuildOverrides(appearances))
        {
            // Replacing an object in place is only safe when it is what the form says it is.
            if (reader.GetObject(number) is not PdfDict || value is PdfStream)
                throw new InvalidDataException($"The form names object {number} as a field, but it is not a dictionary.");
            update.Put(number, reader.GenerationOf(number), value);
        }
        appearances.WriteFieldFont();
        return update.Write(out _);
    }

    /// <summary>Writes field appearances, and the fonts they use, as new objects of an incremental update.</summary>
    private sealed class UpdateAppearances(IncrementalUpdate update) : IAppearanceTarget
    {
        private int _helvetica, _zapf;
        private AppearanceFont? _fieldFont;

        public Fonts.TrueTypeFont? FieldFace { get; init; }

        public bool Tagged => false;

        public AppearanceFont? FieldFont => FieldFace is null ? null : _fieldFont ??= new AppearanceFont(FieldFace, update.Reserve());

        public void WriteFieldFont()
        {
            if (_fieldFont is { } f) f.Font.Write(new UpdateSink(update), f.Id, subsetCff: false);
        }

        public int Helvetica => _helvetica != 0 ? _helvetica : _helvetica = Font("Helvetica", " /Encoding /WinAnsiEncoding");
        public int ZapfDingbats => _zapf != 0 ? _zapf : _zapf = Font("ZapfDingbats", "");

        public int AddStream(string dictEntries, ReadOnlySpan<byte> data)
        {
            int id = update.Reserve();
            update.PutStream(id, dictEntries, data);
            return id;
        }

        private int Font(string baseFont, string extra)
        {
            int id = update.Reserve();
            update.Put(id, System.Text.Encoding.ASCII.GetBytes($"<< /Type /Font /Subtype /Type1 /BaseFont /{baseFont}{extra} >>"));
            return id;
        }
    }
}
