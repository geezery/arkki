using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Arkki.Pdf.Internal;
using Arkki.Pdf.Merging;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf;

/// <summary>
/// Writes a <see cref="PdfDocument"/> to a stream: one instance for each save. The steps are methods that share the
/// writer, the object numbers and the importer, and <see cref="Save"/> runs them in their order. The order in which
/// object numbers are reserved decides the bytes of the file, so a change here shows in the gate.
/// </summary>
internal sealed class DocumentSaver
{
    private readonly PdfDocument _doc;
    private readonly IReadOnlyList<PdfPage> _pages;
    private readonly PdfWriter _w;
    private readonly ByteBuf _b = new(1024);
    private readonly DateTimeOffset _created;
    private readonly string _date;
    private readonly byte[]? _metadata;
    private readonly StructureView? _structure;
    private readonly byte[] _id16;

    private int _encryptId, _catalogId, _pagesId, _infoId, _resourcesId;
    private int[] _pageIds = [];
    private int[] _contentIds = [];
    private Dictionary<string, string>?[] _renames = [];
    private SaveContext _ctx = null!;
    private PageImporter? _importer;
    private FormFlattening? _flattening;
    private StructureWriter? _tags;
    private bool _keepsTags;
    private MergedFormFonts? _formFonts;
    private OwnResources _own = null!;

    public DocumentSaver(PdfDocument doc, Stream output)
    {
        _doc = doc;
        _pages = doc.Pages;
        _created = doc.Info.CreationDate ?? DateTimeOffset.Now;
        if (IsArchival) ValidatePdfA();
        if (doc.Tagged) TaggingRules.Validate(doc, _structure = new StructureView(doc.Structure, _pages));
        _metadata = PdfAWriter.Metadata(doc.Info, _created, doc.PdfA, doc.PdfUA1, doc.XmpSchemas);
        _date = PdfDocument.FormatDate(_created);
        _id16 = SHA256.HashData(Encoding.UTF8.GetBytes($"{doc.Info.Title}|{_date}|{_pages.Count}|{ContentFingerprint()}"))[..16];
        // With nothing compressed, objects stay readable in a text editor, which is what that setting is for.
        _w = new PdfWriter(output) { Compression = doc.Compression, PackObjects = doc.CompressObjects && doc.Compression != CompressionLevel.NoCompression };
    }

    public void Save()
    {
        ReserveNumbers();
        PrepareImports();
        WriteContents();
        WriteResources();
        WritePages();
        WriteCatalog();
        WriteInfo();
        _ctx.WriteFieldFont();
        if (_doc.Encryption is not null) _w.WriteObject(_encryptId, _w.Encryptor!.Dictionary, encrypt: false, pack: false);
        _w.Finish(_catalogId, _infoId, _id16, _encryptId);
    }

    private bool IsArchival => _doc.PdfA != PdfAProfile.None;

    private void ValidatePdfA()
    {
        string name = PdfAWriter.Name(_doc.PdfA);
        void Refuse(bool wrong, string reason)
        {
            if (wrong) throw new InvalidOperationException(name + reason);
        }

        Refuse(_doc.Encryption is not null, " does not allow encryption.");
        Refuse(_pages.Any(p => p.IsImported), " mode supports only new pages, not those of an opened file.");
        Refuse(_doc.Graphics.Any(g => !g.IsMadeHere), " mode does not support page graphics (PdfGraphic) of another PDF, whose page cannot be vouched for. One made of an SVG file is allowed.");
        Refuse(_pages.Any(p => p.Width is < 3 or > 14400 || p.Height is < 3 or > 14400), " page dimensions must be between 3 and 14400 points.");
        Refuse(_doc.AddedImages.Any(i => i.IsCmyk) || _doc.Graphics.Any(g => g.IsCmyk), " mode supports RGB and grayscale images, not CMYK ones.");
        Refuse(_doc.AddedFonts.Any(f => f.HasMissingGlyph), " requires the selected fonts to contain every drawn glyph.");
        foreach (PdfFont f in _doc.AddedFonts)
            Refuse(f.IsUsed && f.Face.IsCff && f.CffProgram(subset: true) is null,
                $" needs a subset of a font with CFF outlines, and {f.Face.PostScriptName} cannot be subset.");
        ValidateFieldFont(name);
        // Levels U and A: every glyph maps to a character. The three below are the ones the standard says map to nothing.
        if (PdfAWriter.Conformance(_doc.PdfA) != "B")
            Refuse(_doc.AddedFonts.Any(f => f.DrawnCharacters.AsSpan().IndexOfAny('\0', '\uFEFF', '\uFFFE') >= 0),
                " needs a character for every drawn glyph, and U+0000, U+FEFF and U+FFFE do not count as one.");
        Refuse(PdfAWriter.Part(_doc.PdfA) == 2 && _doc.Attachments.Count != 0,
            " allows only attachments that are PDF/A files themselves, which Arkki does not check; part 3 (PdfAProfile.A3b) allows XML attachments.");
        Refuse(_doc.Attachments.Any(a => a.Source is not null),
            " mode supports only attachments added to this document, not ones that came with an opened file.");
        Refuse(_doc.Attachments.Any(a => a.MimeType is not ("application/xml" or "text/xml")),
            " mode supports XML attachments with MIME type application/xml or text/xml.");
    }

    /// <summary>The text of form fields is drawn when they are written, so the characters are looked at here.</summary>
    private void ValidateFieldFont(string name)
    {
        foreach (FieldAnnotation field in _pages.SelectMany(p => p.Annotations).OfType<FieldAnnotation>())
        {
            if (field.ShownText is not { } shown) continue;
            if (_doc.Form.FieldFont is not { } font)
                throw new InvalidOperationException($"{name} needs every font embedded, and the text of the field '{field.Name}' would be in Helvetica: set PdfForm.FieldFont.");
            string text = string.Concat(shown);
            if (font.MissingCharacters(text) is { Count: > 0 } missing)
                throw new InvalidOperationException($"{name} needs a glyph for every drawn character, and PdfForm.FieldFont has none for U+{missing[0].Value:X4} in the field '{field.Name}'.");
            // A character that is no letter is not counted as missing, but one without a glyph is drawn as the sign for a missing one all the same.
            foreach (char c in text)
                if (char.IsControl(c) && c is not ('\n' or '\r') && !font.HasGlyph(c))
                    throw new InvalidOperationException($"{name} needs a glyph for every drawn character, and PdfForm.FieldFont has none for U+{(int)c:X4} in the field '{field.Name}'.");
            if (PdfAWriter.Conformance(_doc.PdfA) != "B" && text.AsSpan().IndexOfAny('\0', '\uFEFF', '\uFFFE') >= 0)
                throw new InvalidOperationException($"{name} needs a character for every drawn glyph, and U+0000, U+FEFF and U+FFFE in the field '{field.Name}' do not count as one.");
            if (font.IsCff && CffSubset(font, text) is null)
                throw new InvalidOperationException($"{name} needs a subset of a font with CFF outlines, and {font.PostScriptName}, the font of the form's fields, cannot be subset.");
        }

        static byte[]? CffSubset(Fonts.TrueTypeFont font, string text)
        {
            var trial = new PdfFont(font, AppearanceFont.ResourceName, null);
            trial.Show(text, 1, kerning: false, ligatures: false, new ByteBuf(text.Length * 4));
            return trial.CffProgram(subset: true);
        }
    }

    /// <summary>The encryption dictionary, the document's fixed objects and every page get their numbers first.</summary>
    private void ReserveNumbers()
    {
        if (_doc.Encryption is not null)
        {
            _encryptId = _w.Reserve();
            _w.Encryptor = _doc.Encryption.CreateEncryptor(_id16, _encryptId);
        }
        _catalogId = _w.Reserve(); _pagesId = _w.Reserve(); _infoId = _w.Reserve(); _resourcesId = _w.Reserve();

        _pageIds = new int[_pages.Count];
        var index = new Dictionary<PdfPage, int>(_pages.Count);
        for (int i = 0; i < _pages.Count; i++) { _pageIds[i] = _w.Reserve(); index[_pages[i]] = i; }
        _ctx = new SaveContext(_w, p => index.TryGetValue(p, out int i) ? _pageIds[i] : null) { FieldFace = _doc.Form.FieldFont, Archival = IsArchival, SubsetCff = _doc.SubsetsCff };
        _keepsTags = _pages.Any(HasTags);
        if (_structure is null && !_keepsTags) return;
        int[] marks = [.. _pages.Select(p => _structure is not null || HasTags(p) ? p.OwnMarks + p.Canvas.Marks.Count : -1)];
        _tags = new StructureWriter(_w, _pageIds, marks, _structure, _names);
        if (_structure is not null) _ctx.Structure = _tags;
    }

    private readonly StructureNames _names = new();
    private FlattenedTags? _flattenedTags;

    /// <summary>True for a page of an opened file that has tags, which come along.</summary>
    private static bool HasTags(PdfPage page) => page.Source?.Structure is not null;

    /// <summary>Imported pages are registered with the importer, with the form's edits and the fields to flatten.</summary>
    private void PrepareImports()
    {
        for (int i = 0; i < _pages.Count; i++)
        {
            if (!_pages[i].IsImported) continue;
            _importer ??= new PageImporter(_w, _doc.Compression);
            _importer.RegisterPage(_pages[i].Source!, _pages[i].SourcePage!, _pageIds[i]);
        }
        if (_keepsTags)
        {
            // Before anything is copied: annotations and forms are written with their keys.
            _flattenedTags = new FlattenedTags();
            _tags!.Copy = new StructureCopy(_w, _importer!, _names, _flattenedTags);
            for (int i = 0; i < _pages.Count; i++) if (HasTags(_pages[i])) _tags.Copy.AddPage(_pages[i].Source!, _pages[i].SourceIndex, i, _tags.NextKey);
        }
        if (_importer is not null) _importer.Overrides = _doc.Form.BuildOverrides(_ctx);
        _flattening = FormFlattening.Build(_ctx, _pages, _doc.Form, _importer, _flattenedTags);
        for (int i = 0; _flattenedTags is not null && i < _pages.Count; i++) if (_flattenedTags.AddedTo(i) is > 0 and var added) _tags!.AddMarks(i, added);
        if (_importer is not null) _formFonts = MergedFormFonts.Build(FormReaders(), _importer.Overrides);
    }

    /// <summary>The opened files whose forms the saved document carries: they have a form and a page in it.</summary>
    private IEnumerable<PdfReader> FormReaders() => _doc.Readers.Where(r => r.AcroForm is not null && _pages.Any(p => p.Source == r));

    /// <summary>Page content streams: a new page's drawing, an imported page's stamp, and after either the flattened fields.</summary>
    private void WriteContents()
    {
        _contentIds = new int[_pages.Count];
        _renames = new Dictionary<string, string>?[_pages.Count];
        for (int i = 0; i < _pages.Count; i++)
        {
            ReadOnlySpan<byte> flattened = _flattening is null ? default : _flattening.Content(i);
            if (_pages[i].IsImported && _pages[i].Canvas.IsEmpty && flattened.IsEmpty) continue;
            _contentIds[i] = _w.Reserve();
            ReadOnlySpan<byte> content = _pages[i].Canvas.Content;
            // A stamp on a page that already uses this document's resource names is written with names free there.
            if (_pages[i].IsImported && (_renames[i] = _doc.StampRenames(_pages[i])) is { } map) content = StampNames.Apply(content, map);
            // A stamp without tags is decoration to a reader of a page that has them.
            if (_structure is null && HasTags(_pages[i]) && !_pages[i].Canvas.IsEmpty) content = PdfDocument.AsArtifact(content);
            if (!flattened.IsEmpty) content = PdfDocument.WithFlattenedFields(content, flattened);
            _w.WriteStream(_contentIds[i], "", content, compress: _doc.Compression != CompressionLevel.NoCompression);
        }
    }

    /// <summary>Shared resources: only fonts that were actually used get embedded.</summary>
    private void WriteResources()
    {
        var fonts = new ByteBuf(128);
        foreach (PdfFont font in _doc.AddedFonts)
        {
            if (!font.IsUsed) continue;
            int id = _w.Reserve();
            font.Write(_w, id, _doc.SubsetsCff);
            fonts.Ascii(" /").Ascii(font.ResourceName).Sp().Int(id).Ascii(" 0 R");
        }
        var xobjects = new ByteBuf(64);
        for (int i = 0; i < _doc.AddedImages.Count; i++)
        {
            int id = _w.Reserve();
            _doc.AddedImages[i].Write(_w, id);
            xobjects.Ascii(" /AkI").Int(i + 1).Sp().Int(id).Ascii(" 0 R");
        }
        _doc.WriteGraphics(_w, xobjects);
        if (_flattening is not null) xobjects.Ascii(_flattening.XObjects);
        var states = new ByteBuf(64);
        IReadOnlyList<double> opacities = _doc.Opacities;
        for (int i = 0; i < opacities.Count; i++)
            states.Ascii(" /AkG").Int(i + 1).Ascii(" << /ca ").Num(opacities[i]).Ascii(" /CA ").Num(opacities[i]).Ascii(" >>");
        _own = new OwnResources(Encoding.ASCII.GetString(fonts.Span), Encoding.ASCII.GetString(xobjects.Span), Encoding.ASCII.GetString(states.Span));

        var resources = new ByteBuf(256);
        resources.Ascii("<< /Font <<").Ascii(_own.Fonts).Ascii(" >> /XObject <<").Ascii(_own.XObjects).Ascii(" >>");
        if (_own.States.Length > 0) resources.Ascii(" /ExtGState <<").Ascii(_own.States).Ascii(" >>");
        resources.Ascii(" >>");
        _w.WriteObject(_resourcesId, resources);
    }

    /// <summary>The page objects with their annotations, then the page tree.</summary>
    private void WritePages()
    {
        bool archivalTransparency = IsArchival && (_doc.Opacities.Any(o => o < 1) || _doc.AddedImages.Any(image => image.HasSoftMask) || _doc.Graphics.Any(g => g.HasTransparency));
        for (int i = 0; i < _pages.Count; i++)
        {
            PdfPage page = _pages[i];
            var annots = new List<int>();
            foreach (PageAnnotation a in page.Annotations)
            {
                if (a.IsFlattened) continue; // drawn into the page instead
                int id = a.Write(_ctx, _pageIds[i]);
                if (id <= 0) continue;
                annots.Add(id);
                _ctx.Structure?.Written(a, id);
            }

            if (page.IsImported)
            {
                _importer!.WritePage(page.Source!, page.SourcePage!, _pageIds[i], _pagesId,
                    new PageExtras(page.Rotation, _contentIds[i], _renames[i] is { } map ? StampNames.Apply(_own, map) : _own, annots, HasTags(page) ? i : -1));
                continue;
            }
            _b.Reset();
            _b.Ascii("<< /Type /Page /Parent ").Int(_pagesId).Ascii(" 0 R /MediaBox [0 0 ")
                .Num(page.Width).Sp().Num(page.Height).Ascii("] /Resources ").Int(_resourcesId)
                .Ascii(" 0 R /Contents ").Int(_contentIds[i]).Ascii(" 0 R");
            if (page.Rotation != 0) _b.Ascii(" /Rotate ").Int(page.Rotation);
            if (_ctx.Tagged) _b.Ascii(" /StructParents ").Int(i).Ascii(" /Tabs /S");
            if (archivalTransparency) _b.Ascii(" /Group << /S /Transparency /CS /DeviceRGB >>");
            if (annots.Count > 0)
            {
                _b.Ascii(" /Annots [");
                foreach (int id in annots) _b.Int(id).Ascii(" 0 R ");
                _b.Ascii("]");
            }
            _b.Ascii(" >>");
            _w.WriteObject(_pageIds[i], _b);
        }

        _b.Reset();
        _b.Ascii("<< /Type /Pages /Count ").Int(_pages.Count).Ascii(" /Kids [");
        foreach (int id in _pageIds) _b.Int(id).Ascii(" 0 R ");
        _b.Ascii("] >>");
        _w.WriteObject(_pagesId, _b);
    }

    // Bookmarks and attachments that came with an opened file are copied from it, like its pages.
    private PageImporter Importer() => _importer ??= new PageImporter(_w, _doc.Compression);

    /// <summary>Bookmarks, attachments and names, then the catalog that points to them and holds the form.</summary>
    private void WriteCatalog()
    {
        int structureId = _tags?.Write(_doc.Language) ?? 0;
        int outlineId = _doc.WriteOutline(_w, _ctx, Importer);
        int namesId = _doc.WriteAttachments(_w, _created, Importer, _doc.NamedDestinations(Importer), out var associated);

        _b.Reset();
        _b.Ascii("<< /Type /Catalog /Pages ").Int(_pagesId).Ascii(" 0 R");
        if (!string.IsNullOrEmpty(_doc.Language))
        {
            _b.Ascii(" /Lang ");
            PdfSerializer.WriteString(_b, PdfSerializer.TextBytes(_doc.Language), hex: false);
        }
        // Tags that leave pages out, or that their file did not vouch for, are written as what they are.
        bool marked = _pages.All(p => p.Source?.Structure is not { IsMarked: false }), suspect = _structure is null && !_pages.All(HasTags);
        if (structureId > 0) _b.Ascii(" /MarkInfo << /Marked ").Ascii(marked ? "true" : "false").Ascii(suspect ? " /Suspects true" : "").Ascii(" >> /StructTreeRoot ").Int(structureId).Ascii(" 0 R");
        // PDF/UA-1 wants the title shown in the window's title bar, where a viewer otherwise shows the file's name.
        // So does every reader of a tagged document that has a title: it is what is read out when the file opens.
        if (_doc.PdfUA1 || structureId > 0 && !string.IsNullOrWhiteSpace(_doc.Info.Title))
            _b.Ascii(_doc.PrintAtActualSize ? " /ViewerPreferences << /PrintScaling /None /DisplayDocTitle true >>" : " /ViewerPreferences << /DisplayDocTitle true >>");
        else if (_doc.PrintAtActualSize) _b.Ascii(" /ViewerPreferences << /PrintScaling /None >>");
        if (outlineId > 0) _b.Ascii(" /Outlines ").Int(outlineId).Ascii(_doc.Outline.ShowsOnOpen ? " 0 R /PageMode /UseOutlines" : " 0 R");
        if (namesId > 0) _b.Ascii(" /Names ").Int(namesId).Ascii(" 0 R");
        _doc.WriteNavigation(_b, Importer);
        if (_metadata is not null) PdfAWriter.WriteCatalogEntries(_w, _b, _metadata, outputIntent: IsArchival);
        if (associated.Count > 0)
        {
            _b.Ascii(" /AF [");
            foreach (int id in associated) _b.Int(id).Ascii(" 0 R ");
            _b.Ascii("]");
        }
        WriteAcroForm();
        _b.Ascii(" >>");
        // By itself, so that a reader that repairs a damaged file finds it without decoding anything.
        _w.WriteObject(_catalogId, _b.Span, pack: false);
    }

    private void WriteAcroForm()
    {
        _ctx.WriteFieldTree();
        var imported = new List<string>();
        // The fonts the fields' /DA name, under the names MergedFormFonts gave them.
        var sourceFonts = new ByteBuf(64);
        var fontNames = new HashSet<string>(StringComparer.Ordinal) { "Helv", "ZaDb" };
        if (_ctx.UsedFieldFont) fontNames.Add(AppearanceFont.ResourceName);
        if (_importer is not null)
        {
            foreach (PdfReader r in FormReaders())
            {
                PdfDict form = r.AcroForm!;
                if (r.Resolve(form.Get("Fields")) is PdfArray fields)
                    foreach (PdfValue f in fields.Items)
                        if (_flattening?.IsGone(r, f) != true) imported.Add(_importer.MapValue(r, f));
                if (r.Resolve(form.Get("DR")) is PdfDict dr && r.Resolve(dr.Get("Font")) is PdfDict fd)
                    foreach (var e in fd.Entries)
                        if (_formFonts!.NameIn(r, e.Key) is var name && fontNames.Add(name))
                            sourceFonts.Ascii(" /").Bytes(Encoding.Latin1.GetBytes(name)).Sp().Ascii(_importer.MapValue(r, e.Value));
            }
        }
        if (_ctx.NewFields.Count == 0 && imported.Count == 0) return;
        _b.Ascii(" /AcroForm << /Fields [");
        foreach (int id in _ctx.NewFields) _b.Int(id).Ascii(" 0 R ");
        foreach (string f in imported) _b.Ascii(f).Sp();
        // A tagged or archival form names only the fonts it draws with, so that one whose text has a font of its own has every font embedded.
        bool helvetica = !_ctx.EmbedsAll || _ctx.UsedHelvetica;
        _b.Ascii("] /DR << /Font <<");
        if (helvetica) _b.Ascii(" /Helv ").Int(_ctx.Helvetica).Ascii(" 0 R");
        if (!_ctx.EmbedsAll) _b.Ascii(" /ZaDb ").Int(_ctx.ZapfDingbats).Ascii(" 0 R");
        if (_ctx.UsedFieldFont) _b.Sp().Ascii(_ctx.FieldFont!.Entry);
        _b.Bytes(sourceFonts.Span)
            .Ascii(" >> >>").Ascii(helvetica ? " /DA (/Helv 0 Tf 0 g)" : _ctx.UsedFieldFont ? $" /DA (/{AppearanceFont.ResourceName} 0 Tf 0 g)" : "").Ascii(_ctx.HasSignatureFields ? " /SigFlags 1 >>" : " >>");
    }

    private void WriteInfo()
    {
        _b.Reset();
        _b.Ascii("<<");
        WriteInfo("Title", _doc.Info.Title);
        WriteInfo("Author", _doc.Info.Author);
        WriteInfo("Subject", _doc.Info.Subject);
        WriteInfo("Keywords", _doc.Info.Keywords);
        WriteInfo("Creator", _doc.Info.Creator);
        WriteInfo("Producer", PdfDocument.Producer);
        _b.Ascii(" /CreationDate (").Ascii(_date).Ascii(") /ModDate (").Ascii(_date).Ascii(") >>");
        _w.WriteObject(_infoId, _b);
    }

    private void WriteInfo(string key, string? value)
    {
        if (string.IsNullOrEmpty(value)) return;
        _b.Ascii(" /").Ascii(key).Sp().TextString(value);
    }

    private long ContentFingerprint()
    {
        long sum = 17;
        foreach (PdfPage p in _pages) sum = sum * 31 + p.Canvas.Content.Length;
        return sum;
    }
}
