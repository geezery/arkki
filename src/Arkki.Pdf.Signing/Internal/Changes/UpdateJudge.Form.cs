using Arkki.Pdf.Internal;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Signing.Internal.Changes;

// The form: fields that are filled in, signature fields that are signed or added.
internal sealed partial class UpdateJudge
{
    /// <summary>A field or a widget of the version before the update. <see cref="Name"/> is the full name of the field it belongs to.</summary>
    private sealed record Field(string Name, string? Type, bool IsSigned);

    private readonly Dictionary<int, Field> _fields = [];
    private readonly HashSet<string> _names = [];
    private HashSet<string>? _signedNow;
    // Widgets of signature fields this update brought, and whether each is an invisible document timestamp.
    private readonly Dictionary<int, bool> _newFields = [];

    private void FindFields()
    {
        if (_before.Resolve(_before.AcroForm?.Get("Fields")) is PdfArray fields) Find(fields, "", null, false, 0);

        void Find(PdfArray items, string prefix, string? inheritedType, bool signedAbove, int depth)
        {
            if (depth > 32) throw new CannotJudgeException("the form's fields are nested too deeply");
            foreach (PdfValue item in items.Items)
            {
                Step();
                if (_before.Resolve(item) is not PdfDict d || (item is PdfRef seen && _fields.ContainsKey(seen.Number))) continue;
                string? partial = _before.Resolve(d.Get("T")) is PdfString t ? PdfSerializer.DecodeText(t.Bytes) : null;
                if ((_steps += partial is null ? 0 : (prefix.Length + partial.Length) / 32) > MaxSteps) throw new CannotJudgeException("the form's names are too long to judge");
                string name = partial is null ? prefix : prefix.Length == 0 ? partial : prefix + "." + partial;
                string? type = _before.Resolve(d.Get("FT")) is PdfName ft ? ft.Encoded : inheritedType;
                bool signed = signedAbove || (type == "Sig" && _before.Resolve(d.Get("V")) is not (null or PdfNull));
                if (item is PdfRef r) _fields[r.Number] = new Field(name, type, signed);
                _names.Add(name);
                if (_before.Resolve(d.Get("Kids")) is PdfArray kids) Find(kids, name, type, signed, depth + 1);
            }
        }
    }

    private void Form()
    {
        PdfValue? wasAt = _before.Catalog!.Get("AcroForm"), nowAt = _after.Catalog!.Get("AcroForm");
        PdfDict was = _before.AcroForm ?? new PdfDict([]), now = _after.AcroForm ?? new PdfDict([]);
        if (nowAt is PdfRef at && _changed.Contains(at.Number) && (IsNew(at.Number) ? !_uses.Any(at.Number) : wasAt is PdfRef same && same.Number == at.Number && UsedOnlyAs(at.Number, "AcroForm")))
            _explained.Add(at.Number);
        foreach (string key in Structure.ChangedKeys(was, now))
        {
            switch (key)
            {
                case "Fields" or "SigFlags": break;
                case "NeedAppearances" when _level >= 2: break;
                case "DA" when _level >= 2 && was.Get(key) is null: break;
                case "DR" when _level >= 2: break;
                default: Problem($"the form's /{Short(key)} was {(was.Get(key) is null ? "added" : now.Get(key) is null ? "removed" : "changed")}"); break;
            }
        }
        if (_level >= 2) Resources(was.Get("DR"), now.Get("DR"), 0);
        FieldList(was.Get("Fields"), now.Get("Fields"));
        foreach (var (number, field) in _fields) if (_changed.Contains(number)) Changed(number, field);
    }

    /// <summary>The fonts and the like that appearances share: what was there stays, and new ones may come beside them.</summary>
    private void Resources(PdfValue? was, PdfValue? now, int depth)
    {
        PdfDict? before = _before.Resolve(was) as PdfDict, after = _after.Resolve(now) as PdfDict;
        if (after is null) { if (before is not null) Problem("the form's resources were removed"); return; }
        if (now is PdfRef at && _changed.Contains(at.Number) && !_explained.Contains(at.Number))
        {
            // The same dictionary may be a page's resources as well; then it is not the form's to change.
            bool own = _uses.Of(at.Number).All(u => u.Key == "DR" || (depth > 0 && _explained.Contains(u.Owner)) || (depth > 0 && IsFormObject(u.Owner)));
            if (!own || (IsNew(at.Number) && _uses.Any(at.Number))) return;
            _explained.Add(at.Number);
        }
        foreach (string key in Structure.ChangedKeys(before ?? new PdfDict([]), after))
        {
            PdfValue? old = before?.Get(key);
            if (old is not null && (depth > 0 || _before.Resolve(old) is not PdfDict)) Problem($"the form's resource /{Short(key)} was changed");
            else if (old is null) Explain(after.Get(key), (_, _) => false);
        }
        if (depth == 0)
            foreach (var e in before?.Entries ?? [])
                if (after.Get(e.Key) is null) Problem($"the form's resource /{Short(e.Key)} was removed");
        if (depth == 0)
            foreach (var e in after.Entries)
                if (before?.Get(e.Key) is { } kind && _before.Resolve(kind) is PdfDict) Resources(kind, e.Value, 1);
    }

    private bool IsFormObject(int number) =>
        (_before.Catalog!.Get("AcroForm") is PdfRef form && form.Number == number)
        || (_before.Catalog.Get("AcroForm") is PdfDict && _before.Trailer.Get("Root") is PdfRef root && root.Number == number)
        || (_before.AcroForm?.Get("DR") is PdfRef resources && resources.Number == number);

    /// <summary>The form's list of fields: every field stays, in its place, and new signature fields follow.</summary>
    private void FieldList(PdfValue? was, PdfValue? now)
    {
        List<PdfValue> before = (_before.Resolve(was) as PdfArray)?.Items ?? [], after = (_after.Resolve(now) as PdfArray)?.Items ?? [];
        if (now is PdfRef at && _changed.Contains(at.Number) && (IsNew(at.Number) ? !_uses.Any(at.Number) : UsedOnlyAs(at.Number, "Fields"))) _explained.Add(at.Number);
        if (after.Count < before.Count || before.Where((item, i) => !Structure.Same(item, after[i])).Any())
        {
            Problem("fields were removed from the form or put in another order");
            return;
        }
        foreach (PdfValue item in after.Skip(before.Count)) NewField(item);
    }

    private void NewField(PdfValue item)
    {
        if (item is not PdfRef r || !_changed.Contains(r.Number) || !IsNew(r.Number) || _uses.Any(r.Number) || _after.GetObject(r.Number) is not PdfDict d || d is PdfStream)
        {
            Problem("something other than a new field was added to the form's fields");
            return;
        }
        string name = _after.Resolve(d.Get("T")) is PdfString t ? PdfSerializer.DecodeText(t.Bytes) : "";
        string what = $"the new form field '{Short(name)}'";
        if (_after.Resolve(d.Get("FT")) is not PdfName { Encoded: "Sig" }) { Problem($"{what} is not a signature field"); return; }
        if (name.Length == 0 || name.Contains('.') || !_names.Add(name)) { Problem($"{what} has a name that is empty, taken or not a plain one"); return; }
        foreach (var e in d.Entries)
            if (e.Key is not ("Type" or "Subtype" or "FT" or "T" or "TU" or "V" or "Rect" or "AP" or "AS" or "F" or "Ff" or "P" or "Lock" or "SV" or "MK" or "DA" or "BS" or "Border" or "M" or "NM"))
            { Problem($"{what} has a /{Short(e.Key)}, which a signature field added later may not"); return; }

        bool timestamp = false;
        if (_after.Resolve(d.Get("V")) is not (null or PdfNull) && !NewSignature(d, what, out timestamp)) return;
        bool invisible = IsInvisible(d);
        if (!(timestamp && invisible))
        {
            if (_level < 2) { Problem($"{what} was added, and the document allows no changes"); return; }
            if (_locks.For(name) is { } why) { Problem($"{what} was added, but {why}"); return; }
        }
        _newFields[r.Number] = timestamp && invisible;
        _explained.Add(r.Number);
        foreach (string key in (string[])["AP", "Lock", "SV", "MK"]) Explain(d.Get(key), (_, _) => false);
    }

    /// <summary>The signature a field was given: a dictionary of its own, made by this update.</summary>
    private bool NewSignature(PdfDict field, string what, out bool timestamp)
    {
        timestamp = false;
        if (field.Get("V") is not PdfRef v || !_changed.Contains(v.Number) || !IsNew(v.Number) || _uses.Any(v.Number)
            || _after.GetObject(v.Number) is not PdfDict signature || signature is PdfStream || _after.Resolve(signature.Get("ByteRange")) is not PdfArray)
        {
            Problem($"{what} was given something that is not a new signature");
            return false;
        }
        timestamp = SignatureFields.IsDocumentTimestamp(_after, signature);
        _explained.Add(v.Number);
        Explain(signature, (_, _) => false); // what it says may be in objects of its own
        return true;
    }

    private bool IsInvisible(PdfDict widget) =>
        widget.Get("AP") is null && (_after.ReadRect(widget.Get("Rect")) is not { } r || r[0] == r[2] || r[1] == r[3]);

    /// <summary>A field, or one of its widgets, that was there before.</summary>
    private void Changed(int number, Field field)
    {
        string what = $"the form field '{Short(field.Name)}'";
        // The problem is told once; the object counts as explained either way.
        _explained.Add(number);
        if (_before.GetObject(number) is not PdfDict was || _after.GetObject(number) is not PdfDict now || was is PdfStream || now is PdfStream)
        { Problem($"{what} was removed or replaced by something else"); return; }
        if (!UsedOnlyAs(number, "Fields", "Kids", "Annots", "Parent", "Obj", "CO", "T", "IRT", "Popup"))
        { Problem($"{what} was changed, and the document also uses it as something else"); return; }

        List<string> keys = Structure.ChangedKeys(was, now);
        bool signature = field.Type == "Sig";
        if (signature && field.IsSigned) { Problem($"the signed signature field '{Short(field.Name)}' was changed (/{Short(keys[0])})"); return; }
        bool timestamp = false;
        if (signature)
        {
            if (!keys.Contains("V") || _after.Resolve(now.Get("V")) is null or PdfNull)
            {
                // A widget of its own goes along with its field, which has the signature.
                if (was.Get("T") is not null || !IsSignedNow(field.Name)) { Problem($"the empty signature field '{Short(field.Name)}' was changed without signing it"); return; }
            }
            else if (!NewSignature(now, what, out timestamp)) return;
            timestamp &= IsInvisible(now);
        }
        foreach (string key in keys)
        {
            bool allowed = signature
                ? key is "V" or "AP" or "AS" or "Rect" or "F" or "M" || (key == "Lock" && was.Get(key) is null)
                : key is "V" or "AP" or "AS" or "I" or "RV" or "M";
            if (!allowed) { Problem($"{what} was changed in more than its value (/{Short(key)})"); return; }
        }
        if (!timestamp)
        {
            if (_level < 2) { Problem($"{what} was {(signature ? "signed" : "filled in")}, and the document allows no changes"); return; }
            if (_locks.For(field.Name) is { } why) { Problem($"{what} was {(signature ? "signed" : "filled in")}, but {why}"); return; }
        }
        // The value and the appearance may be objects of their own, also ones the field had, unless others use them.
        foreach (string key in (string[])["AP", "V", "RV", "I", "Lock"])
            if (!(signature && key == "V") && keys.Contains(key) | now.Get(key) is PdfRef or PdfDict) Explain(now.Get(key), (owner, _) => owner == number);
    }

    private bool IsSignedNow(string name) => (_signedNow ??= [.. SignatureFields.Find(_after).Select(s => s.Name)]).Contains(name);

    /// <summary>
    /// True when every use of an object is under one of these keys, also when that is through a list that is an object
    /// itself: then every use of that list must be under one of them too.
    /// </summary>
    private bool UsedOnlyAs(int number, params string[] keys) => UsedOnlyAs(number, keys, 0);

    private bool UsedOnlyAs(int number, string[] keys, int depth)
    {
        Step();
        if (depth > MaxDepth) throw new CannotJudgeException("lists are nested too deeply");
        return _uses.Of(number).All(u => u.Key == "[]" ? u.Owner != number && UsedOnlyAs(u.Owner, keys, depth + 1) : keys.Contains(u.Key));
    }
}
