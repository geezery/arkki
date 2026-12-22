using Arkki.Pdf.Internal;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Signing.Internal.Changes;

/// <summary>
/// Judges one update of a signed file: the version before it against the version after it. It is an allow-list: each
/// object the update changed or added must be explained by a rule, which marks it in <see cref="_explained"/>. What is
/// left unexplained at the end is not permitted, whatever it is.
/// <para>A rule explains an object by its place in the file (a field in the form, an annotation of a page), and only if
/// nothing used the object in another role before (<see cref="References"/>). An object that is new must not have been
/// referred to before either: defining a missing object changes what refers to it.</para>
/// </summary>
internal sealed partial class UpdateJudge
{
    /// <summary>The most objects and values looked at in judging one update.</summary>
    private const int MaxSteps = 3_000_000;
    private const int MaxProblems = 50, MaxDepth = 256;

    private readonly PdfReader _before, _after;
    private readonly int _level;
    private readonly FormLocks _locks;
    private readonly SortedSet<int> _changed = [];
    private readonly HashSet<int> _explained = [];
    private readonly References _uses;
    private readonly List<string> _problems = [];
    private int _steps;

    private UpdateJudge(PdfReader before, PdfReader after)
    {
        _before = before;
        _after = after;
        _level = Level(before);
        _locks = FormLocks.Read(before);
        FindChanged();
        HashSet<int> store = StoreObjects(before, ref _steps);
        _uses = new References(before, new HashSet<int>(_changed.Concat(store)), Step);
        // What the store holds stays its own only while every use of it is the catalog's /DSS or another of its own.
        int root = (before.Trailer.Get("Root") as PdfRef)?.Number ?? -1;
        _storeOnly.UnionWith(store);
        for (bool removed = true; removed;)
        {
            removed = false;
            foreach (int number in _storeOnly.ToList())
            {
                Step();
                if (_uses.Of(number).All(u => (u.Owner == root && u.Key == "DSS") || _storeOnly.Contains(u.Owner))) continue;
                _storeOnly.Remove(number);
                removed = true;
            }
        }
    }

    /// <summary>What the update did that it may not have; empty when everything is permitted.</summary>
    public static List<string> Judge(PdfReader before, PdfReader after)
    {
        var judge = new UpdateJudge(before, after);
        judge.Run();
        return judge._problems;
    }

    private void Run()
    {
        Trailer();
        PdfDict was = _before.Catalog ?? throw new CannotJudgeException("the document catalog is missing");
        PdfDict now = _after.Catalog ?? throw new CannotJudgeException("the document catalog is missing");
        FindFields();
        Catalog(was, now);
        Form();
        Pages();
        Containers();
        foreach (int number in _changed)
            if (!_explained.Contains(number)) Problem($"{Describe(number)} was {(IsNew(number) ? "added" : "changed")}, which no rule for {Rule} allows");
    }

    /// <summary>
    /// The strictest permission in force before the update: 1 allows no changes but validation data and timestamps, 2
    /// also filling and signing, 3 also comments. Without a certification it is 3, what a file is expected to go through.
    /// </summary>
    private static int Level(PdfReader reader)
    {
        int level = 3;
        void Take(PdfValue? value) => level = Math.Min(level, reader.Resolve(value) is PdfNumber n && n.IntValue is >= 1 and <= 3 ? n.IntValue : 2);
        bool Signature(PdfDict? signature)
        {
            bool certifies = false;
            if (reader.Resolve(signature?.Find("Reference")) is not PdfArray references) return false;
            foreach (PdfValue item in references.Items)
                if (reader.Resolve(item) is PdfDict d && reader.Resolve(d.Find("TransformMethod")) is PdfName n2 && n2.Decoded == "DocMDP")
                {
                    Take((reader.Resolve(d.Find("TransformParams")) as PdfDict)?.Find("P"));
                    certifies = true;
                }
            return certifies;
        }
        foreach (var (_, field, signature) in SignatureFields.Find(reader))
        {
            Signature(signature);
            if (reader.Resolve(field.Find("Lock")) is PdfDict fieldLock && fieldLock.Find("P") is { } p) Take(p);
        }
        if (reader.Resolve(reader.Catalog?.Find("Perms")) is PdfDict perms && perms.Find("DocMDP") is { } certification)
        {
            if (!Signature(reader.Resolve(certification) as PdfDict)) Take(null); // it does not say: what the standard takes for granted
        }
        return level;
    }

    private string Rule => _level switch
    {
        1 => "a document that allows no changes",
        2 => "filling in and signing",
        _ => "filling in, signing and commenting",
    };

    private void FindChanged()
    {
        var numbers = new HashSet<int>();
        foreach (var (number, entry) in _after.Entries)
        {
            var was = _before.EntryOf(number);
            // An object in an object stream also changes with the stream.
            if (entry != was || (entry.Type == 2 && _before.EntryOf((int)entry.Offset) != _after.EntryOf((int)entry.Offset))) numbers.Add(number);
        }
        foreach (int number in numbers)
        {
            Step();
            if (number == 0)
            {
                if (_after.EntryOf(0).Type != 0) throw new CannotJudgeException("the update gives object number 0 a value");
                continue;
            }
            if (!Structure.Same(_before.GetObject(number), _after.GetObject(number))) _changed.Add(number);
        }
    }

    private void Trailer()
    {
        foreach (string key in Structure.ChangedKeys(Plain(_before.Trailer), Plain(_after.Trailer)))
        {
            switch (key)
            {
                case "Size" or "Prev" or "Type" or "Index" or "W" or "Filter" or "DecodeParms" or "Length": break;
                case "ID":
                    // The first half names the document, the second its version.
                    if (_before.Resolve(_before.Trailer.Get("ID")) is PdfArray { Items: [var was, ..] } && (_after.Resolve(_after.Trailer.Get("ID")) is not PdfArray { Items: [var now, ..] } || !Structure.Same(was, now)))
                        Problem("the document's identifier was changed");
                    break;
                default: Problem($"the trailer's /{Short(key)} was changed"); break;
            }
        }

        static PdfDict Plain(PdfDict trailer) => new(trailer.Entries);
    }

    private void Catalog(PdfDict was, PdfDict now)
    {
        if (_before.Trailer.Get("Root") is not PdfRef root) return;
        foreach (string key in Structure.ChangedKeys(was, now))
        {
            switch (key)
            {
                case "AcroForm" or "DSS": break; // judged on their own
                case "Extensions" when _before.Resolve(was.Get(key)) is null or PdfDict && _after.Resolve(now.Get(key)) is PdfDict extensions:
                    // Naming the extension a file uses, such as ESIC for PAdES; one named before stays as it was.
                    foreach (var e in (_before.Resolve(was.Get(key)) as PdfDict)?.Entries ?? [])
                        if (!Structure.Same(e.Value, extensions.Get(e.Key))) Problem("an extension the catalog names was changed");
                    Explain(now.Get(key), (owner, k) => owner == root.Number && k == "Extensions");
                    break;
                default:
                    Problem($"the catalog's /{Short(key)} was {(was.Get(key) is null ? "added" : now.Get(key) is null ? "removed" : "changed")}");
                    break;
            }
        }
        // Its problems have been told. A signature names the whole document by its catalog.
        if (UsedOnlyAs(root.Number, "Root", "Data")) _explained.Add(root.Number);
        ValidationData(now);
    }

    /// <summary>
    /// The document security store: certificates, revocation information and what groups them. Nothing in it is shown,
    /// so an object may change for it only when nothing but the store used it: a store that names a page's content as a
    /// certificate explains nothing about that content.
    /// </summary>
    private void ValidationData(PdfDict catalog)
    {
        if (catalog.Get("DSS") is not { } store) return;
        int root = (_before.Trailer.Get("Root") as PdfRef)?.Number ?? -1;
        Explain(store, (owner, key) => (owner == root && key == "DSS") || _storeOnly.Contains(owner));
    }

    /// <summary>
    /// The objects of the version before that only the document security store uses: reached from the catalog's /DSS,
    /// and used by nothing else, directly or through objects that something else uses.
    /// </summary>
    private readonly HashSet<int> _storeOnly = [];

    private static HashSet<int> StoreObjects(PdfReader reader, ref int steps)
    {
        var found = new HashSet<int>();
        if (reader.Catalog?.Get("DSS") is not { } store) return found;
        var stack = new Stack<(PdfValue Value, int Depth)>();
        stack.Push((store, 0));
        while (stack.Count > 0)
        {
            var (value, depth) = stack.Pop();
            if (++steps > MaxSteps) throw new CannotJudgeException("the update is too large to judge");
            if (depth > MaxDepth) throw new CannotJudgeException("objects are nested too deeply");
            switch (value)
            {
                case PdfRef r when found.Add(r.Number) && reader.GetObject(r.Number) is { } target: stack.Push((target, depth + 1)); break;
                case PdfArray a: foreach (PdfValue item in a.Items) stack.Push((item, depth + 1)); break;
                case PdfDict d: foreach (var e in d.Entries) stack.Push((e.Value, depth + 1)); break;
            }
        }
        return found;
    }

    /// <summary>New cross-reference and object streams; what an object stream holds is judged object by object.</summary>
    private void Containers()
    {
        foreach (int number in _changed)
            if (IsNew(number) && !_uses.Any(number) && _after.GetObject(number) is PdfStream s && (s.IsType("XRef") || s.IsType("ObjStm")))
                _explained.Add(number);
    }

    // ---- explaining ---------------------------------------------------------------------------

    private bool IsNew(int number) => _before.GetObject(number) is null or PdfNull;

    /// <summary>
    /// Explains what a value of the new version leads to: new objects, and changed ones when <paramref name="allowed"/>
    /// accepts every use they had, or the use is by an object just explained. Objects that did not change are passed through to reach those.
    /// </summary>
    private void Explain(PdfValue? value, Func<int, string, bool> allowed) => Explain(value, allowed, [], [], 0);

    private void Explain(PdfValue? value, Func<int, string, bool> allowed, HashSet<int> visited, HashSet<int> accepted, int depth)
    {
        Step();
        if (depth > MaxDepth) throw new CannotJudgeException("objects are nested too deeply");
        switch (value)
        {
            case PdfRef r:
                if (!visited.Add(r.Number)) return;
                if (_changed.Contains(r.Number))
                {
                    if (_explained.Contains(r.Number)) return;
                    bool ok = IsNew(r.Number) ? !_uses.Any(r.Number) : _uses.Of(r.Number).All(u => allowed(u.Owner, u.Key) || accepted.Contains(u.Owner));
                    if (!ok) return;
                    _explained.Add(r.Number);
                    accepted.Add(r.Number);
                }
                else if (_before.GetObject(r.Number) is PdfDict page && (page.IsType("Page") || page.IsType("Pages") || page.IsType("Catalog"))) return;
                Explain(_after.GetObject(r.Number), allowed, visited, accepted, depth + 1);
                break;
            case PdfArray a:
                foreach (PdfValue item in a.Items) Explain(item, allowed, visited, accepted, depth + 1);
                break;
            case PdfDict d:
                foreach (var e in d.Entries) if (e.Key is not ("Parent" or "P")) Explain(e.Value, allowed, visited, accepted, depth + 1);
                break;
        }
    }

    private void Step()
    {
        if (++_steps > MaxSteps) throw new CannotJudgeException("the update is too large to judge");
    }

    private void Problem(string text)
    {
        if (_problems.Count < MaxProblems) _problems.Add(text);
    }

    private static string Short(string text) => text.Length <= 100 ? text : text[..100] + "...";

    /// <summary>An object in words, by what it is and what uses it.</summary>
    private string Describe(int number)
    {
        if (_fields.TryGetValue(number, out var field)) return $"the form field '{Short(field.Name)}' (object {number})";
        PdfValue? value = _before.GetObject(number) is { } was and not PdfNull ? was : _after.GetObject(number);
        string? type = (value as PdfDict)?.Get("Type") is PdfName n ? Short(n.Encoded) : null;
        if (type is not ("Page" or "Pages")) foreach (var use in _uses.Of(number))
        {
            if (_fields.TryGetValue(use.Owner, out var owner)) return $"object {number}, which the form field '{Short(owner.Name)}' uses,";
            if (use.Key == "Contents") return $"the content of a page (object {number})";
        }
        return type switch
        {
            "Page" => $"a page (object {number})",
            "Pages" => $"the list of pages (object {number})",
            "Metadata" => $"the document's metadata (object {number})",
            null => _before.Trailer.Get("Info") is PdfRef info && info.Number == number ? $"the document information (object {number})" : $"object {number}",
            _ => $"object {number} (/{type})",
        };
    }
}
