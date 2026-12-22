using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Signing.Internal.Changes;

// Pages: nothing of them may change but their lists of annotations, for new signature fields and, where allowed, comments.
internal sealed partial class UpdateJudge
{
    private void Pages()
    {
        for (int i = 0; i < _before.Pages.Count; i++)
        {
            Step();
            int number = _before.Pages[i].Ref.Number;
            PdfDict was = _before.Pages[i].Dict;
            if (_changed.Contains(number))
            {
                if (_after.GetObject(number) is not PdfDict changed || changed is PdfStream) continue; // left unexplained
                List<string> keys = Structure.ChangedKeys(was, changed);
                _explained.Add(number);
                foreach (string key in keys)
                    if (key != "Annots") Problem($"page {i + 1} was changed (/{Short(key)})");
            }
            if (_after.GetObject(number) is PdfDict now) Annotations(i + 1, was.Get("Annots"), now.Get("Annots"));
        }
    }

    private void Annotations(int page, PdfValue? was, PdfValue? now)
    {
        bool listChanged = now is PdfRef at && _changed.Contains(at.Number);
        List<PdfValue> before = (_before.Resolve(was) as PdfArray)?.Items ?? [], after = (_after.Resolve(now) as PdfArray)?.Items ?? [];
        if (listChanged && now is PdfRef list && (IsNew(list.Number) ? !_uses.Any(list.Number) : UsedOnlyAs(list.Number, "Annots"))) _explained.Add(list.Number);

        // What stays must stay in its order: the later is drawn over the earlier.
        int next = 0;
        foreach (PdfValue item in after)
        {
            Step();
            int found = next;
            while (found < before.Count && !Structure.Same(before[found], item)) found++;
            if (found < before.Count)
            {
                for (; next < found; next++) Removed(page, before[next]);
                next = found + 1;
            }
            else Added(page, item, before);
        }
        for (; next < before.Count; next++) Removed(page, before[next]);
        foreach (PdfValue item in before) if (item is PdfRef r && _changed.Contains(r.Number) && !_explained.Contains(r.Number)) ChangedAnnotation(page, r.Number);
    }

    private void Removed(int page, PdfValue item)
    {
        Step();
        if (_level < 3 || (item is PdfRef r && _fields.ContainsKey(r.Number)) || IsWidget(_before.Resolve(item))) Problem($"an annotation was removed from page {page}");
    }

    private void Added(int page, PdfValue item, List<PdfValue> before)
    {
        if (item is PdfRef r && _newFields.ContainsKey(r.Number)) return;
        if (before.Any(b => { Step(); return Structure.Same(b, item); })) { Problem($"the annotations of page {page} were put in another order"); return; }
        if (_level < 3) { Problem($"an annotation was added to page {page}"); return; }
        if (item is PdfRef old && (!_changed.Contains(old.Number) || !IsNew(old.Number) || _uses.Any(old.Number))) { Problem($"something the document already had was added to page {page} as an annotation"); return; }
        if (_after.Resolve(item) is not PdfDict d || !IsComment(d)) { Problem($"something that is no comment was added to page {page}"); return; }
        if (item is PdfRef at) _explained.Add(at.Number);
        Content(d, 0);
    }

    private void ChangedAnnotation(int page, int number)
    {
        if (_before.GetObject(number) is not PdfDict was || IsWidget(was)) return; // a widget outside the form stays unexplained
        if (_level < 3) { Problem($"an annotation of page {page} was changed (object {number})"); _explained.Add(number); return; }
        if (!UsedOnlyAs(number, "Annots", "IRT", "Popup", "Parent", "Obj")) return;
        PdfValue? now = _after.GetObject(number);
        if (now is null or PdfNull) { _explained.Add(number); return; } // removed, which the list of the page tells
        if (now is not PdfDict d || d is PdfStream || !IsComment(d) || !Structure.Same(was.Find("Subtype"), d.Find("Subtype"))) return;
        _explained.Add(number);
        Content(d, number);
    }

    private void Content(PdfDict annotation, int owner)
    {
        foreach (var e in annotation.Entries)
            if (e.Key is not ("P" or "Parent" or "IRT" or "Dest")) Explain(e.Value, (o, _) => o == owner && owner != 0);
    }

    private bool IsWidget(PdfValue? value) => value is PdfDict d && _before.Resolve(d.Find("Subtype")) is PdfName { Decoded: "Widget" };

    /// <summary>
    /// Annotations people make when commenting, and links that go to a page or an address. Files, media and anything
    /// that acts by itself are not comments.
    /// </summary>
    private bool IsComment(PdfDict d)
    {
        // Keys and names are read as viewers read them, escapes decoded: /#41 is /A.
        if (HasEscapedKey(d) || d.Find("AA") is not null) return false;
        if (_after.Resolve(d.Find("A")) is not (null or PdfNull)
            && (_after.Resolve(d.Find("A")) is not PdfDict action || HasEscapedKey(action) || action.Find("Next") is not null
                || _after.Resolve(action.Find("S")) is not PdfName { Encoded: "URI" or "GoTo" })) return false;
        return _after.Resolve(d.Find("Subtype")) is PdfName { Encoded: "Text" or "FreeText" or "Link" or "Line" or "Square" or "Circle" or "Polygon" or "PolyLine"
            or "Highlight" or "Underline" or "Squiggly" or "StrikeOut" or "Stamp" or "Caret" or "Ink" or "Popup" };
    }

    /// <summary>True when a key is written with escapes, which no writer needs and which hides what the key is from a quick look.</summary>
    private static bool HasEscapedKey(PdfDict d) => d.Entries.Any(e => e.Key.Contains('#'));
}
