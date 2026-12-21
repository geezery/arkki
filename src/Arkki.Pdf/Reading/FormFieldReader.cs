using System.Globalization;
using System.Text;
using Arkki.Pdf.Internal;

namespace Arkki.Pdf.Reading;

/// <summary>
/// Reads the document's form fields: walks the tree under the catalog's /AcroForm /Fields, whose nodes hand their
/// name, type, flags and value down, and lists each terminal field with its widgets. A node is walked once however
/// many times it is linked, and the depth is limited.
/// </summary>
internal sealed class FormFieldReader(PdfReader reader)
{
    private readonly List<PdfFormField> _fields = [];
    private readonly HashSet<int> _visited = [];

    public List<PdfFormField> Read()
    {
        if (reader.AcroForm is { } form && reader.Resolve(form.Get("Fields")) is PdfArray top)
            foreach (PdfValue f in top.Items) Field(f, null, null, null, null, 0);
        return _fields;
    }

    private void Field(PdfValue node, string? parentName, string? ft, PdfValue? ff, PdfValue? v, int depth)
    {
        if (depth > ReaderLimits.FieldDepth || node is not PdfRef nr || !_visited.Add(nr.Number) || reader.Resolve(nr) is not PdfDict d) return;
        string? partial = reader.Resolve(d.Get("T")) is PdfString t ? PdfSerializer.DecodeText(t.Bytes) : null;
        string? name = partial is null ? parentName : parentName is null ? partial : parentName + "." + partial;
        ft = (reader.Resolve(d.Get("FT")) as PdfName)?.Encoded ?? ft;
        ff = d.Get("Ff") ?? ff;
        v = d.Get("V") ?? v;

        var kids = (reader.Resolve(d.Get("Kids")) as PdfArray)?.Items ?? [];
        var fieldKids = kids.Where(k => reader.Resolve(k) is PdfDict kd && kd.Get("T") is not null).ToList();
        if (fieldKids.Count > 0)
        {
            foreach (PdfValue k in fieldKids) Field(k, name, ft, ff, v, depth + 1);
            return;
        }
        if (name is null) return;

        // A terminal field: its widgets are its kids without names, or the field itself.
        var widgets = kids.OfType<PdfRef>().Select(k => k.Number).ToList();
        if (widgets.Count == 0) widgets.Add(nr.Number);

        int flags = (reader.Resolve(ff) as PdfNumber)?.IntValue ?? 0;
        PdfFieldKind kind = ft switch
        {
            "Tx" => PdfFieldKind.Text,
            "Ch" => PdfFieldKind.Choice,
            "Sig" => PdfFieldKind.Signature,
            "Btn" => (flags & (1 << 16)) != 0 ? PdfFieldKind.PushButton : (flags & (1 << 15)) != 0 ? PdfFieldKind.RadioButton : PdfFieldKind.CheckBox,
            _ => PdfFieldKind.Unknown,
        };
        string? value = reader.Resolve(v) switch
        {
            PdfString s => PdfSerializer.DecodeText(s.Bytes),
            PdfName n => n.Encoded,
            PdfArray a when a.Items.Count > 0 && reader.Resolve(a.Items[0]) is PdfString s0 => PdfSerializer.DecodeText(s0.Bytes),
            _ => null,
        };

        // Every chosen option of a list box: /V is then an array of strings.
        List<string>? selected = kind == PdfFieldKind.Choice && reader.Resolve(v) is PdfArray chosen
            ? [.. chosen.Items.Take(ReaderLimits.FieldOptions).Select(reader.Resolve).OfType<PdfString>().Select(s => PdfSerializer.DecodeText(s.Bytes))]
            : null;

        var options = new List<string>();
        List<string>? exports = null;
        if (kind is PdfFieldKind.CheckBox or PdfFieldKind.RadioButton)
        {
            foreach (int w in widgets)
                if (reader.Resolve(reader.GetObject(w)) is PdfDict wd && reader.Resolve(wd.Get("AP")) is PdfDict ap && reader.Resolve(ap.Get("N")) is PdfDict n)
                    foreach (var e in n.Entries) if (e.Key != "Off" && !options.Contains(e.Key)) options.Add(e.Key);
        }
        else if (kind == PdfFieldKind.Choice && reader.Resolve(d.Get("Opt")) is PdfArray opt)
        {
            // An option is the text the reader sees, or a pair: the value the form stores, then the text.
            exports = [];
            foreach (PdfValue o in opt.Items.Take(ReaderLimits.FieldOptions))
            {
                PdfValue? export = reader.Resolve(o), item = export;
                if (export is PdfArray pair && pair.Items.Count == 2) (export, item) = (reader.Resolve(pair.Items[0]), reader.Resolve(pair.Items[1]));
                if (item is not PdfString os) continue;
                options.Add(PdfSerializer.DecodeText(os.Bytes));
                exports.Add(PdfSerializer.DecodeText((export as PdfString ?? os).Bytes));
            }
            if (exports.SequenceEqual(options)) exports = null;
        }

        double fontSize = 0;
        if (reader.Resolve(d.Get("DA")) is PdfString da)
        {
            string[] parts = Encoding.Latin1.GetString(da.Bytes).Split(' ', StringSplitOptions.RemoveEmptyEntries);
            int tf = Array.IndexOf(parts, "Tf");
            if (tf >= 1) double.TryParse(parts[tf - 1], NumberStyles.Float, CultureInfo.InvariantCulture, out fontSize);
        }

        _fields.Add(new PdfFormField(name, kind, value, (flags & 1) != 0, options)
        {
            Reader = reader, ObjectNumber = nr.Number, Widgets = widgets, FontSize = fontSize, Multiline = (flags & (1 << 12)) != 0,
            IsComboBox = kind == PdfFieldKind.Choice && (flags & (1 << 17)) != 0,
            IsEditable = kind == PdfFieldKind.Choice && (flags & (1 << 17)) != 0 && (flags & (1 << 18)) != 0,
            IsMultiSelect = kind == PdfFieldKind.Choice && (flags & (1 << 21)) != 0,
            Exports = exports, Selected = selected,
        });
    }
}
