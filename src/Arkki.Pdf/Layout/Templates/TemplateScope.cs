namespace Arkki.Pdf.Layout;

/// <summary>
/// What a template is read against: the application's resources, the data, the styles the template defined,
/// and the limits that keep a hostile template from growing without end. In a check there is no data: every
/// value counts as present, every placeholder is empty and every list has one item, so all of the template is read.
/// </summary>
internal sealed class TemplateScope
{
    /// <summary>How deep elements may nest. Layout recurses once for each level.</summary>
    public const int MaxDepth = 64;
    /// <summary>
    /// How many elements, rows and repeated items one document may hold: a repeat inside a repeat multiplies.
    /// Room for a statement of tens of thousands of rows, and low enough that laying the document out ends:
    /// a column that breaks over pages copies its remaining children for each page.
    /// </summary>
    public const int MaxElements = 250_000;
    /// <summary>How many characters of text one document may hold after its placeholders are filled.</summary>
    public const long MaxCharacters = 16_000_000;

    private readonly List<TemplateData> _data = [];
    private readonly Dictionary<string, TextStyle> _styles;
    // The limits and the parts being read are shared with every fork of the scope: a table's carried-forward row is read
    // in a fork, and a fork that started afresh would let a part use itself, or a nesting multiply, without end.
    private readonly Budget _budget;

    private sealed class Budget
    {
        public int Depth, Elements;
        public long Characters;
        public readonly List<string> OpenParts = [];
        public int FieldCount;
        // The names of the form fields so far; a radio group's with the values of its buttons.
        public readonly Dictionary<string, HashSet<string>?> Fields = new(StringComparer.Ordinal);
        // What stands before a dot in those names: "customer" of "customer.name".
        public readonly HashSet<string> FieldParents = new(StringComparer.Ordinal);
    }

    /// <param name="resources">The application's fonts, styles, images and hyphenators.</param>
    /// <param name="data">The values; null for a check.</param>
    /// <param name="styles">The styles the template defines, by name.</param>
    /// <param name="page">The page, in a header or a footer; null in the content.</param>
    public TemplateScope(TemplateResources resources, TemplateData? data, Dictionary<string, TextStyle> styles, PageContext? page)
    {
        Resources = resources;
        if (data is not null) _data.Add(data);
        Check = data is null;
        _styles = styles;
        Page = page;
        Numbers = resources.Numbers;
        _budget = new Budget();
    }

    private TemplateScope(TemplateScope from, TemplateData[] frames, Budget? budget = null)
    {
        _budget = budget ?? from._budget;
        Resources = from.Resources;
        Check = from.Check;
        _styles = from._styles;
        Page = from.Page;
        Parts = from.Parts;
        Theme = from.Theme;
        Numbers = from.Numbers;
        RepeatedPlace = from.RepeatedPlace;
        _data.AddRange(frames);
    }

    /// <summary>The parts the template defines under <c>"parts"</c>, by name; they come before the application's.</summary>
    public Dictionary<string, System.Text.Json.JsonElement> Parts { get; init; } = new(StringComparer.Ordinal);

    /// <summary>The theme in force: the template's own values with the application's laid on top.</summary>
    public TemplateTheme? Theme { get; init; }

    /// <summary>How the template's numbers are written; null when neither the template nor the application says.</summary>
    public NumberStyle? Numbers { get; set; }

    /// <summary>
    /// What is being read when it is drawn again on every page, such as "the header"; null for what is drawn once. A form
    /// field has one place, so it cannot be there.
    /// </summary>
    public string? RepeatedPlace { get; init; }

    /// <summary>Starts reading a part; pair with <see cref="LeavePart"/>. A part that uses itself, directly or through others, is refused.</summary>
    public void EnterPart(TemplateNode use, string name)
    {
        List<string> open = _budget.OpenParts;
        if (open.Contains(name))
            throw use.Error("name", $"the part '{name}' uses itself: {string.Join(" → ", open)} → {name}.");
        open.Add(name);
    }

    /// <summary>Ends reading the part <see cref="EnterPart"/> started.</summary>
    public void LeavePart() => _budget.OpenParts.RemoveAt(_budget.OpenParts.Count - 1);

    /// <summary>Puts values in front of the others while a part is read; pair with <see cref="PopData"/>.</summary>
    public void PushData(TemplateData data) => _data.Add(data);

    /// <summary>Takes away the values <see cref="PushData"/> put in front.</summary>
    public void PopData() => _data.RemoveAt(_data.Count - 1);

    /// <summary>The data in view right now, outermost first: kept to read something later as if it stood here.</summary>
    public TemplateData[] Frames() => [.. _data];

    /// <summary>
    /// A scope for reading later, while rendering, under limits of its own: the parts open now stay open in it, so a
    /// part still cannot use itself, and the depth goes on from here. Its forks share its limits.
    /// </summary>
    public TemplateScope Detached()
    {
        var budget = new Budget { Depth = _budget.Depth };
        budget.OpenParts.AddRange(_budget.OpenParts);
        return new TemplateScope(this, [.. _data], budget);
    }

    /// <summary>A scope that sees the data of <paramref name="frames"/>, under the same limits as this one.</summary>
    public TemplateScope Fork(TemplateData[] frames) => new(this, frames);

    /// <summary>The same scope for reading what is drawn again on every page.</summary>
    public TemplateScope Repeated(string place) => new(this, [.. _data]) { RepeatedPlace = place };

    /// <summary>The application's objects.</summary>
    public TemplateResources Resources { get; }
    /// <summary>True when the template is only checked, with no data.</summary>
    public bool Check { get; }
    /// <summary>The page a header or footer is built for; null elsewhere.</summary>
    public PageContext? Page { get; }

    /// <summary>Counts an element and a level of nesting; pair with <see cref="Leave"/>.</summary>
    public void Enter(TemplateNode node)
    {
        Count(node);
        if (++_budget.Depth > MaxDepth) throw node.Error($"elements are nested more than {MaxDepth} deep.");
    }

    /// <summary>Leaves the level <see cref="Enter"/> opened.</summary>
    public void Leave() => _budget.Depth--;

    /// <summary>Counts one element, row or repeated item against the limit.</summary>
    public void Count(TemplateNode node)
    {
        if (++_budget.Elements > MaxElements) throw node.Error($"the document grows past {MaxElements} elements; a repeat inside a repeat, or a part used in a part, multiplies.");
    }

    // ---- form fields ----

    /// <summary>How many form fields one document may have, a radio group's every button counted: a form compares the names of all of them.</summary>
    public const int MaxFields = 10_000;
    private const int MaxFieldName = 256;

    /// <summary>
    /// Takes a field's name into the document, so that one the form would refuse while the document is drawn is found now.
    /// <paramref name="button"/> is the button's value when the field is a radio group.
    /// </summary>
    public void AddField(TemplateNode node, string name, string? button)
    {
        if (RepeatedPlace is { } place) throw node.Error($"a form field has one place in the document, and {place} is drawn on every page.");
        if (++_budget.FieldCount > MaxFields) throw node.Error($"the document has more than {MaxFields} form fields.");
        if (name.Length > MaxFieldName) throw node.Error($"a field's name has at most {MaxFieldName} characters.");
        if (name.Length == 0 || name[0] == '.' || name[^1] == '.' || name.Contains("..", StringComparison.Ordinal))
            throw node.Error($"'{name}' is not a field name: it cannot be empty, and neither can a part of it between dots.");
        // In a check a name or a value may be a placeholder, and two fields of which only one is ever present may share a name.
        if (Check) return;

        if (_budget.Fields.TryGetValue(name, out HashSet<string>? buttons))
        {
            if (button is null || buttons is null) throw node.Error($"the document already has a field named '{name}'; in a repeat, make the name from the item's data, such as \"line.{{{{number}}}}\".");
            if (!buttons.Add(button)) throw node.Error($"the radio group '{name}' already has a button with the value '{button}'.");
            return;
        }
        if (_budget.FieldParents.Contains(name)) throw Clash(name + ".…");
        for (int dot = name.IndexOf('.'); dot >= 0; dot = name.IndexOf('.', dot + 1))
        {
            string parent = name[..dot];
            if (_budget.Fields.ContainsKey(parent)) throw Clash(parent);
            _budget.FieldParents.Add(parent);
        }
        _budget.Fields.Add(name, button is null ? null : new HashSet<string>(StringComparer.Ordinal) { button });

        InvalidDataException Clash(string other) => node.Error($"the document has a field named '{other}', so '{name}' cannot be a field too: one would be a part of the other's name.");
    }

    // ---- styles ----

    /// <summary>The style of that name: one the template defined, or else one the application supplied.</summary>
    public bool TryGetStyle(string name, out TextStyle style) => _styles.TryGetValue(name, out style!) || Resources.Styles.TryGet(name, out style);

    /// <summary>Records a style the template defines, in place of any earlier one of the same name.</summary>
    public void DefineStyle(string name, TextStyle style) => _styles[name] = style;

    // ---- data ----

    private bool TryGet(string name, out object value)
    {
        // The innermost repeated item first, then what is around it.
        for (int i = _data.Count - 1; i >= 0; i--)
            if (_data[i].TryGet(name, out value)) return true;
        value = "";
        return false;
    }

    /// <summary>The text under a key that must be there, with its placeholders filled.</summary>
    public string Text(TemplateNode owner, string key) => Expand(owner.Required(key));

    /// <summary>The text of a node, with its placeholders filled.</summary>
    public string Expand(TemplateNode text)
    {
        string result;
        try
        {
            result = TemplateText.Expand(text.Text, (Scope: this, Node: text), static (s, name, format) => s.Scope.Value(s.Node, name, format));
        }
        catch (FormatException e)
        {
            throw text.Error(e.Message);
        }
        if ((_budget.Characters += result.Length) > MaxCharacters) throw text.Error($"the document's text grows past {MaxCharacters} characters.");
        return result;
    }

    private string Value(TemplateNode node, string name, TemplateFormat? format)
    {
        // Said in a check too, whose placeholders are otherwise empty.
        if (format is not null && Numbers is null)
            throw node.Error($"'{name}' has a number format, and nothing says how numbers are written: give the template \"numbers\", such as \"fi\", or set TemplateResources.Numbers.");
        if (name is TemplateText.PageNumber or TemplateText.PageCount)
        {
            if (format is not null) throw node.Error($"{{{{{name}}}}} takes no format.");
            if (Page is not { } page) throw node.Error($"{{{{{name}}}}} is known only in the header and the footer.");
            return (name == TemplateText.PageNumber ? page.PageNumber : page.PageCount).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        if (Check) return "";
        if (!TryGet(name, out object value)) throw node.Error($"the data has no value named '{name}'.");
        return value switch
        {
            TemplateNumber number => format is { } f ? f.Write(number.Value, Numbers!) : number.Text,
            // Nothing prints as nothing, with a format too: a value that is not known is not zero.
            string { Length: 0 } => "",
            string text => format is null ? text
                : throw node.Error($"'{name}' is a text in the data, and a format takes a number: set it as a decimal, or without quotes in JSON."),
            _ => throw node.Error($"'{name}' is a list in the data; a placeholder takes a text."),
        };
    }

    /// <summary>The number a text passes on when it is one placeholder and nothing else; null when it is a text.</summary>
    public TemplateNumber? PassedNumber(TemplateNode text) =>
        TemplateText.OnlyName(text.Text) is { } name && TryGet(name, out object value) ? value as TemplateNumber : null;

    /// <summary>True when the data has a text that is not empty, or a list that is not empty, under the name.</summary>
    public bool IsPresent(TemplateNode node, string name)
    {
        if (!TemplateText.IsName(name)) throw node.Error("when", "must be the name of a value in the data.");
        if (Check) return true;
        return TryGet(name, out object value) && value is not ("" or TemplateData[] { Length: 0 });
    }

    /// <summary>
    /// Visits the entries of the array under a key, in order. An entry <c>{"repeat": "lines", "item": …}</c> is
    /// visited once for each item of that list, with the item's values in front of the others, and an object
    /// with <c>"when"</c> is skipped when its value is absent.
    /// </summary>
    public void Each(TemplateNode owner, string key, Action<TemplateNode> visit, bool required = false)
    {
        foreach (TemplateNode entry in owner.Items(key, required)) Visit(entry, visit);
    }

    private void Visit(TemplateNode entry, Action<TemplateNode> visit)
    {
        if (!entry.IsObject || !entry.Has("repeat"))
        {
            if (!entry.IsObject || entry.String("when") is not { } when || IsPresent(entry, when)) visit(entry);
            return;
        }

        string name = entry.RequiredString("repeat");
        if (!TemplateText.IsName(name)) throw entry.Error("repeat", "must be the name of a list in the data.");
        TemplateNode item = entry.Required("item");
        entry.Done();
        Enter(entry);
        try
        {
            if (Check)
            {
                Visit(item, visit);
                return;
            }
            if (!TryGet(name, out object value)) throw entry.Error("repeat", $"the data has no list named '{name}'.");
            if (value is not TemplateData[] items) throw entry.Error("repeat", $"'{name}' is a text in the data; a repeat takes a list.");
            foreach (TemplateData data in items)
            {
                Count(entry);
                _data.Add(data);
                try { Visit(item.Again(), visit); }
                finally { _data.RemoveAt(_data.Count - 1); }
            }
        }
        finally { Leave(); }
    }
}
