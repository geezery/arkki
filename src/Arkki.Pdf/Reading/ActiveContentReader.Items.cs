using System.Globalization;

namespace Arkki.Pdf.Reading;

// What single actions and files say, and the look through every object.
internal sealed partial class ActiveContentReader
{
    private void One(PdfDict action, Context at)
    {
        _known.Add(action);
        string type = NameOf(action.Find("S")) ?? "";
        PdfValue? script = action.Find("JS");
        if (type == "JavaScript" || script is not null) Add(PdfActiveContentKind.JavaScript, "JavaScript", ScriptLength(script), at);
        if (type is "JavaScript" or "GoTo") return; // a jump inside the document is not active
        if (type.Length == 0 && script is not null) return;
        var (kind, detail) = type switch
        {
            "Launch" => (PdfActiveContentKind.Launch, LaunchTarget(action)),
            "URI" => (PdfActiveContentKind.Uri, reader.Resolve(action.Find("URI")) is PdfString uri ? reader.TextOf(uri) : null),
            "SubmitForm" => (PdfActiveContentKind.SubmitForm, FileName(action.Find("F"))),
            "ImportData" => (PdfActiveContentKind.ImportData, FileName(action.Find("F"))),
            "ResetForm" => (PdfActiveContentKind.ResetForm, null),
            "GoToR" => (PdfActiveContentKind.RemoteDocument, FileName(action.Find("F"))),
            "GoToE" => (PdfActiveContentKind.EmbeddedDocument, FileName(action.Find("F"))),
            "Named" => (PdfActiveContentKind.Named, NameOf(action.Find("N"))),
            "Hide" => (PdfActiveContentKind.Hide, null),
            "Sound" => (PdfActiveContentKind.Sound, null),
            "Movie" => (PdfActiveContentKind.Movie, null),
            "Rendition" => (PdfActiveContentKind.Rendition, FileName(Dict(Dict(action.Find("R"))?.Find("C"))?.Find("D"))),
            "RichMediaExecute" => (PdfActiveContentKind.RichMedia, null),
            _ => (PdfActiveContentKind.Other, (string?)null),
        };
        Add(kind, Cut(type), detail, at);
    }

    private void Add(PdfActiveContentKind kind, string type, string? detail, Context at)
    {
        if (_items.Count >= MaxItems) { _complete = false; return; }
        _items.Add(new PdfActiveContentItem
        {
            Kind = kind, Type = type, Place = at.Place, PageIndex = at.Page, Name = at.Name, Trigger = at.Trigger,
            Detail = detail, RunsOnOpen = at.OnOpen, ObjectNumber = at.Object,
        });
    }

    /// <summary>A file specification with a file in it. One without only names a file, and is no finding.</summary>
    private void File(PdfValue? value, string type, Context at)
    {
        if (Dict(value) is not { } spec) return;
        _known.Add(spec);
        if (Dict(spec.Find("EF")) is not null) Add(PdfActiveContentKind.EmbeddedFile, type, FileName(spec), at);
    }

    /// <summary>The name in a file specification: a string, or a dictionary with one for each system.</summary>
    private string? FileName(PdfValue? value)
    {
        switch (reader.Resolve(value))
        {
            case PdfString s: return reader.TextOf(s);
            case PdfDict d:
                foreach (string key in (string[])["UF", "F", "Unix", "Mac", "DOS"])
                    if (reader.Resolve(d.Find(key)) is PdfString name) return reader.TextOf(name);
                break;
        }
        return null;
    }

    private string? LaunchTarget(PdfDict action)
    {
        // What Windows starts is in a dictionary of its own, with the command's parameters.
        if (Dict(action.Find("Win")) is not { } windows || FileName(windows.Find("F")) is not { } program) return FileName(action.Find("F"));
        return reader.Resolve(windows.Find("P")) is PdfString p ? Cut(program) + " " + Cut(reader.TextOf(p)) : program;
    }

    /// <summary>A script's length in words; its text is never looked at.</summary>
    private string? ScriptLength(PdfValue? script)
    {
        static string Words(int length) => length.ToString(CultureInfo.InvariantCulture) + " characters";
        switch (reader.Resolve(script))
        {
            case PdfString s: return Words(reader.TextOf(s).Length);
            case PdfStream stream:
                if (_scripts.TryGetValue(stream, out string? known)) return known;
                _scripts[stream] = null;
                try { return _scripts[stream] = Words(Internal.PdfSerializer.DecodeText(reader.Decode(stream, MaxScript)).Length); }
                catch (Exception e) when (IsUnreadable(e)) { _complete = false; }
                return null;
            default: return null;
        }
    }

    /// <summary>
    /// Looks through every object, and everything written inside it, for what the known places did not lead to.
    /// </summary>
    private void Everything()
    {
        Walk(reader.Trailer, 0);
        foreach (int number in reader.ObjectNumbers)
        {
            if (_items.Count >= MaxItems) { _complete = false; return; }
            Try(() => Walk(reader.GetObject(number), number));
        }
    }

    // The depth is bounded by the parser, and references are not followed: each object is visited once.
    private void Walk(PdfValue? value, int number)
    {
        if (value is PdfArray a) { foreach (PdfValue item in a.Items) Walk(item, number); return; }
        if (value is not PdfDict d) return;
        if (!_known.Contains(d)) Try(() => Unplaced(d, new Context(PdfActiveContentPlace.Elsewhere, Object: number)));
        if (d is PdfStream && d.Find("F") is { } external && reader.Resolve(external) is PdfString or PdfDict)
            Try(() => Add(PdfActiveContentKind.ExternalStream, "Stream", FileName(external), new Context(PdfActiveContentPlace.Elsewhere, Object: number)));
        foreach (var e in d.Entries) Walk(e.Value, number);
    }

    /// <summary>
    /// Recognises an action by its type and what an action of that type must have, since other dictionaries have an /S
    /// too (a document's structure names its parts so); and a file, by its /EF.
    /// </summary>
    private void Unplaced(PdfDict d, Context at)
    {
        if (d.Find("OnInstantiate") is { } start) Add(PdfActiveContentKind.JavaScript, "OnInstantiate", ScriptLength(start), at);
        if (d.Find("EF") is not null) { File(d, "EmbeddedFile", at); return; }
        string? type = NameOf(d.Find("S"));
        bool action = d.Find("JS") is not null || type switch
        {
            null or "GoTo" => false,
            "JavaScript" => true,
            "URI" => d.Find("URI") is not null,
            "Launch" => d.Find("F") is not null || d.Find("Win") is not null,
            "SubmitForm" or "ImportData" or "GoToR" => d.Find("F") is not null,
            "GoToE" => d.Find("T") is not null || d.Find("F") is not null,
            _ => NameOf(d.Find("Type")) == "Action",
        };
        if (action) One(d, at);
    }

    private PdfDict? Dict(PdfValue? value) => reader.Resolve(value) as PdfDict;

    private string? NameOf(PdfValue? value) => reader.Resolve(value) is PdfName n ? AttachmentReader.DecodeName(n.Encoded) : null;

    private static string Cut(string text) => text.Length <= MaxText ? text : text[..MaxText] + "...";
}
