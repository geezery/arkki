namespace Arkki.Pdf.Reading;

/// <summary>
/// Makes the report of active content. It visits the places the standard puts actions in, to tell where each is and
/// what sets it off, and then every object of the file, to find what stands in a place it did not think of. A part that
/// cannot be read is passed over and makes the report incomplete, never silently clean.
/// </summary>
internal sealed partial class ActiveContentReader(PdfReader reader)
{
    /// <summary>Where an action is: what the findings made from it share.</summary>
    private readonly record struct Context(PdfActiveContentPlace Place, int? Page = null, string? Name = null, string? Trigger = null, bool OnOpen = false, int? Object = null);

    private const int MaxItems = 100_000, MaxSteps = 1_000_000, MaxScript = 16 * 1024 * 1024, MaxText = 1000;

    private readonly List<PdfActiveContentItem> _items = [];
    // What has been reported or is known to be nothing, so the look through all objects does not report it again.
    private readonly HashSet<PdfDict> _known = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<PdfStream, string?> _scripts = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<PdfDict, int> _pageOf = new(ReferenceEqualityComparer.Instance);
    private bool _complete = true;
    private int _steps;

    public PdfActiveContent Read()
    {
        PdfDict? catalog = null;
        Try(() => catalog = reader.Catalog);
        if (catalog is null) _complete = false;
        else
        {
            Try(() => Actions(catalog.Find("OpenAction"), new Context(PdfActiveContentPlace.DocumentOpen, Trigger: "the document is opened", OnOpen: true)));
            Try(() => Events(catalog, new Context(PdfActiveContentPlace.DocumentEvent)));
            Try(() => Names(catalog));
            Try(PlaceAnnotations);
            Try(() => Form(catalog));
        }
        for (int i = 0; i < reader.PageCount && More(); i++) { int page = i; Try(() => Page(page)); }
        if (catalog is not null) Try(() => Bookmarks(catalog));
        Everything();
        return new PdfActiveContent(_items, _complete);
    }

    /// <summary>Does one part; damage in it leaves the rest to be read. A limit the application set still ends it all.</summary>
    private void Try(Action part)
    {
        try { part(); }
        catch (Exception e) when (IsUnreadable(e)) { _complete = false; }
    }

    /// <summary>Damage, or something the reader does not support, such as a filter no viewer needs for a script.</summary>
    private static bool IsUnreadable(Exception e) => e is InvalidDataException or NotSupportedException && !ReaderLimit.IsLimit(e);

    /// <summary>Counts a step; false when there have been too many, or there are too many findings already.</summary>
    private bool More()
    {
        if (_items.Count < MaxItems && _steps++ < MaxSteps) return true;
        return _complete = false;
    }

    private void Names(PdfDict catalog)
    {
        if (Dict(catalog.Find("Names")) is not { } names) return;
        foreach (var (key, value) in NameTree.Walk(reader, names.Find("JavaScript"), "Names"))
        {
            string? name = key is PdfString s ? Cut(reader.TextOf(s)) : null;
            Try(() => Actions(value, new Context(PdfActiveContentPlace.ScriptList, Name: name, Trigger: "the document is opened", OnOpen: true)));
        }
        foreach (var (_, value) in NameTree.Walk(reader, names.Find("EmbeddedFiles"), "Names"))
            Try(() => File(value, "EmbeddedFile", new Context(PdfActiveContentPlace.Attachments)));
    }

    /// <summary>Notes which page each annotation is on, for the fields, whose widgets are annotations.</summary>
    private void PlaceAnnotations()
    {
        for (int i = 0; i < reader.PageCount; i++)
        {
            int page = i;
            Try(() =>
            {
                if (reader.Resolve(reader.Pages[page].Dict.Find("Annots")) is not PdfArray annotations) return;
                foreach (PdfValue a in annotations.Items)
                {
                    if (!More()) return;
                    Try(() => { if (Dict(a) is { } d) _pageOf.TryAdd(d, page); });
                }
            });
        }
    }

    private void Form(PdfDict catalog)
    {
        if (Dict(catalog.Find("AcroForm")) is not { } form) return;
        if (reader.Resolve(form.Find("XFA")) is PdfArray { Items.Count: > 0 } or PdfStream)
            Add(PdfActiveContentKind.XfaForm, "XFA", null, new Context(PdfActiveContentPlace.Form));
        if (reader.Resolve(form.Find("Fields")) is not PdfArray fields) return;
        var visited = new HashSet<PdfDict>(ReferenceEqualityComparer.Instance);
        var waiting = new Stack<(PdfValue Field, string? Parent)>();
        Push(fields, null);
        while (waiting.TryPop(out var next) && More())
        {
            Try(() =>
            {
                if (Dict(next.Field) is not { } d || !visited.Add(d)) return;
                string? own = reader.Resolve(d.Find("T")) is PdfString t ? Cut(reader.TextOf(t)) : null;
                string? name = own is null ? next.Parent : next.Parent is null ? own : Cut(next.Parent + "." + own);
                Holder(d, new Context(PdfActiveContentPlace.FormField, _pageOf.TryGetValue(d, out int page) ? page : null, name));
                if (reader.Resolve(d.Find("Kids")) is PdfArray kids) Push(kids, name);
            });
        }

        void Push(PdfArray items, string? parent)
        {
            for (int i = items.Items.Count - 1; i >= 0 && More(); i--) waiting.Push((items.Items[i], parent));
        }
    }

    private void Page(int index)
    {
        PdfDict page = reader.Pages[index].Dict;
        Events(page, new Context(PdfActiveContentPlace.Page, index));
        if (reader.Resolve(page.Find("Annots")) is not PdfArray annotations) return;
        foreach (PdfValue a in annotations.Items)
        {
            if (!More()) return;
            Try(() => { if (Dict(a) is { } d) Annotation(d, index); });
        }
    }

    private void Annotation(PdfDict d, int page)
    {
        if (_known.Contains(d)) return; // a widget that was read with its field
        var at = new Context(PdfActiveContentPlace.Annotation, page);
        Holder(d, at);
        string? subtype = NameOf(d.Find("Subtype"));
        switch (subtype)
        {
            case "FileAttachment": File(d.Find("FS"), subtype, at); break;
            case "Movie": Add(PdfActiveContentKind.Movie, subtype, FileName(Dict(d.Find("Movie"))?.Find("F")), at); break;
            case "Sound": Add(PdfActiveContentKind.Sound, subtype, null, at); break;
            case "RichMedia" or "3D":
                string? condition = NameOf(Dict(Dict(d.Find("RichMediaSettings"))?.Find("Activation"))?.Find("Condition")) ?? NameOf(Dict(d.Find("3DA"))?.Find("A"));
                Add(PdfActiveContentKind.RichMedia, subtype, null, condition is "PO" or "PV"
                    ? at with { OnOpen = true, Trigger = condition == "PO" ? "its page is opened" : "its page comes into view" } : at);
                break;
        }
    }

    private void Bookmarks(PdfDict catalog)
    {
        var visited = new HashSet<PdfDict>(ReferenceEqualityComparer.Instance);
        var waiting = new Stack<PdfValue?>();
        waiting.Push(Dict(catalog.Find("Outlines"))?.Find("First"));
        while (waiting.TryPop(out PdfValue? item) && More())
        {
            Try(() =>
            {
                if (Dict(item) is not { } d || !visited.Add(d)) return;
                waiting.Push(d.Find("Next"));
                waiting.Push(d.Find("First")); // popped first: the items under this one come before the next
                Holder(d, new Context(PdfActiveContentPlace.Bookmark, Name: reader.Resolve(d.Find("Title")) is PdfString t ? Cut(reader.TextOf(t)) : null));
            });
        }
    }

    /// <summary>What can hold actions: /A for a click, /AA for the events around it.</summary>
    private void Holder(PdfDict d, Context at)
    {
        _known.Add(d);
        Actions(d.Find("A"), at);
        Events(d, at);
    }

    private void Events(PdfDict holder, Context at)
    {
        if (Dict(holder.Find("AA")) is not { } events) return;
        foreach (var e in events.Entries)
        {
            if (!More()) return;
            string key = AttachmentReader.DecodeName(e.Key);
            bool page = at.Place == PdfActiveContentPlace.Page;
            string trigger = key switch
            {
                "O" when page => "the page is opened",
                "C" when page => "the page is closed",
                "WC" => "the document is closed",
                "WS" => "the document is about to be saved",
                "DS" => "the document has been saved",
                "WP" => "the document is about to be printed",
                "DP" => "the document has been printed",
                "E" => "the pointer enters it",
                "X" => "the pointer leaves it",
                "D" => "the mouse button is pressed on it",
                "U" => "the mouse button is released on it",
                "Fo" => "it gets the focus",
                "Bl" => "it loses the focus",
                "PO" => "its page is opened",
                "PC" => "its page is closed",
                "PV" => "its page comes into view",
                "PI" => "its page goes out of view",
                "K" => "a key is typed in it",
                "F" => "its value is formatted",
                "V" => "its value is checked",
                "C" => "a value is calculated",
                _ => $"the event {Cut(key)} happens",
            };
            Try(() => Actions(e.Value, at with { Trigger = trigger, OnOpen = key is "PO" or "PV" || (page && key == "O") }));
        }
    }

    /// <summary>An action, and the actions that follow it: /Next is one more or a list of them.</summary>
    private void Actions(PdfValue? first, Context at)
    {
        var visited = new HashSet<PdfDict>(ReferenceEqualityComparer.Instance);
        var waiting = new Stack<PdfValue?>();
        waiting.Push(first);
        while (waiting.TryPop(out PdfValue? value) && More())
        {
            Try(() =>
            {
                if (Dict(value) is not { } action || !visited.Add(action)) return;
                PdfValue? next = action.Find("Next");
                if (reader.Resolve(next) is PdfArray several)
                {
                    for (int i = several.Items.Count - 1; i >= 0 && More(); i--) waiting.Push(several.Items[i]);
                }
                else if (next is not null) waiting.Push(next);
                One(action, at);
            });
        }
    }
}
