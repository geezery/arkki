using Arkki.Pdf.Internal;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf;

/// <summary>
/// What the signatures of a file say about changing its form: a certification that allows no changes (DocMDP), and
/// the fields a signature locked (FieldMDP, and the signature field's own /Lock).
/// </summary>
internal sealed class FormLocks
{
    // Lock every field, the named ones, or all but the named ones.
    private enum Scope { All, Include, Exclude }

    private readonly List<(Scope Scope, HashSet<string> Names, string Why)> _rules = [];
    private readonly HashSet<int> _lengths = []; // of the names: a field's name made of a million dots has as many parents

    /// <summary>
    /// More names than any real lock lists; a hostile file cannot make a lock cost more than this. A lock that lists
    /// more is refused, not cut: the names left out would be fields a fill could change.
    /// </summary>
    private const int MaxNames = 100_000;

    private long _work;

    /// <summary>Why this field cannot be filled, or null when nothing in the file forbids it.</summary>
    public string? For(string fieldName)
    {
        foreach (var (scope, names, why) in _rules)
        {
            // A lock that names a parent covers the fields under it.
            bool named = names.Contains(fieldName);
            for (int dot = fieldName.IndexOf('.'); dot >= 0 && !named; dot = fieldName.IndexOf('.', dot + 1))
                named = _lengths.Contains(dot) && names.Contains(fieldName[..dot]);
            if (scope == Scope.All || (scope == Scope.Include) == named) return why;
        }
        return null;
    }

    public static FormLocks Read(PdfReader reader)
    {
        var locks = new FormLocks();
        var seen = new HashSet<PdfDict>(ReferenceEqualityComparer.Instance);
        if (reader.Resolve(reader.AcroForm?.Find("Fields")) is PdfArray fields)
            locks.Collect(reader, fields, "", null, new HashSet<int>(), 0, seen);
        // The certification is the signature the catalog's /Perms names; it counts even if no field was found for it.
        if (reader.Resolve(reader.Catalog?.Find("Perms")) is PdfDict perms && reader.Resolve(perms.Find("DocMDP")) is PdfDict certification && seen.Add(certification))
            locks.AddSignature(reader, certification, null, "the certification signature");
        return locks;
    }

    private void Collect(PdfReader reader, PdfArray kids, string prefix, string? inheritedType, HashSet<int> visited, int depth, HashSet<PdfDict> seen)
    {
        // A lock deeper than this would go unseen, and a fill would change a field its signer locked: such a tree is
        // damage, not a form, and no lock is assumed absent in it.
        if (depth > 32) throw new InvalidDataException("The form's fields are nested more than 32 deep.");
        foreach (PdfValue item in kids.Items)
        {
            if (item is PdfRef r && !visited.Add(r.Number)) continue;
            if (reader.Resolve(item) is not PdfDict field) continue;
            string? partial = reader.Resolve(field.Find("T")) is PdfString t ? PdfSerializer.DecodeText(t.Bytes) : null;
            // A list of children may be its own grandchild, and a name of a million characters be taken over by thousands.
            _work += partial is null ? 1 : 1 + prefix.Length + partial.Length;
            if (_work > ReaderLimits.FieldWork) throw new InvalidDataException("The form's fields share too much between them.");
            string name = partial is null ? prefix : prefix.Length == 0 ? partial : prefix + "." + partial;
            string? type = reader.Resolve(field.Find("FT")) is PdfName ft ? ft.Decoded : inheritedType;
            // Only a signature that was made locks anything: an empty signature field's /Lock is a plan, not a lock.
            if (type == "Sig" && reader.Resolve(field.Find("V")) is PdfDict signature && seen.Add(signature))
                AddSignature(reader, signature, reader.Resolve(field.Find("Lock")) as PdfDict, $"the signature '{name}'");
            if (reader.Resolve(field.Find("Kids")) is PdfArray children) Collect(reader, children, name, type, visited, depth + 1, seen);
        }
    }

    private void AddSignature(PdfReader reader, PdfDict signature, PdfDict? fieldLock, string who)
    {
        if (reader.Resolve(signature.Find("Reference")) is PdfArray references)
        {
            foreach (PdfValue item in references.Items.Take(8))
            {
                if (reader.Resolve(item) is not PdfDict reference) continue;
                PdfDict? parameters = reader.Resolve(reference.Find("TransformParams")) as PdfDict;
                switch ((reader.Resolve(reference.Find("TransformMethod")) as PdfName)?.Decoded)
                {
                    case "DocMDP":
                        // /P 1 allows no changes; 2 (the default) and 3 allow filling the form.
                        if (parameters is not null && reader.Resolve(parameters.Find("P")) is PdfNumber { IntValue: 1 })
                            _rules.Add((Scope.All, [], $"{who} certifies the document and allows no changes"));
                        break;
                    case "FieldMDP":
                        if (parameters is not null) AddFieldLock(reader, parameters, who);
                        break;
                }
            }
        }
        if (fieldLock is not null)
        {
            AddFieldLock(reader, fieldLock, who);
            // PDF 2.0: the lock can also set the document's permission, with the same numbers as a certification.
            if (reader.Resolve(fieldLock.Find("P")) is PdfNumber { IntValue: 1 })
                _rules.Add((Scope.All, [], $"{who} allows no changes to the document"));
        }
    }

    /// <summary>Reads /Action and /Fields, which a FieldMDP transform and a signature field's /Lock share.</summary>
    private void AddFieldLock(PdfReader reader, PdfDict parameters, string who)
    {
        Scope? scope = (reader.Resolve(parameters.Find("Action")) as PdfName)?.Decoded switch
        {
            "All" => Scope.All,
            "Include" => Scope.Include,
            "Exclude" => Scope.Exclude,
            _ => null,
        };
        if (scope is null) return;
        var names = new HashSet<string>();
        if (reader.Resolve(parameters.Find("Fields")) is PdfArray fields)
        {
            if (fields.Items.Count > MaxNames) throw new InvalidDataException($"A lock in the form names more than {MaxNames} fields.");
            foreach (PdfValue v in fields.Items)
                if (reader.Resolve(v) is PdfString s) names.Add(PdfSerializer.DecodeText(s.Bytes));
        }
        foreach (string name in names) _lengths.Add(name.Length);
        _rules.Add((scope.Value, names, $"{who} locked it"));
    }
}
