using System.Buffers;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Arkki.Pdf.Layout;

/// <summary>
/// A document layout stored as JSON: the page set-up and the element tree, with placeholders where the
/// data goes. It is for layouts that live in a database and not in code, such as an invoice that each
/// tenant of a system adjusts. Binding gives the same <see cref="FlowDocument"/> and elements that code builds.
/// <code>
/// DocumentTemplate template = DocumentTemplate.Parse(json);          // once; safe to share between threads
/// var resources = new TemplateResources().AddFont("sans", fonts);    // for each document
/// var data = new TemplateData().Set("number", "1187");
/// template.Bind(resources, data).RenderTo(document);
/// </code>
/// A template names its fonts and images and never a file or an address; the application supplies the
/// objects. It has placeholders (<c>{{name}}</c>), repeated entries (<c>"repeat"</c>) and elements that
/// are present only <c>"when"</c> a value is, and no expressions or formats: the application passes
/// finished texts.
/// <para>
/// A template is treated as untrusted input. One that is not valid JSON, has a key or a value the format
/// does not know, names something the application did not supply, is larger than 4 MiB or grows past the
/// limits on nesting, elements and text is refused with <see cref="InvalidDataException"/> and a message
/// that says where, as a JSON path. The same template, resources and data always give the same document.
/// </para>
/// </summary>
public sealed class DocumentTemplate
{
    /// <summary>The largest template read, in bytes of UTF-8.</summary>
    internal const int MaxBytes = 4 * 1024 * 1024;

    // Deeper than any template that passes the limit on nested elements, which is what gives the useful message.
    private const int MaxJsonDepth = 4 * TemplateScope.MaxDepth;

    private readonly JsonElement _root;

    private DocumentTemplate(JsonElement root) => _root = root;

    /// <summary>
    /// Reads a template from UTF-8 JSON. Only the JSON itself is checked here; the elements are checked by
    /// <see cref="Validate"/> and <see cref="Bind(TemplateResources, TemplateData)"/>, which know the fonts.
    /// </summary>
    /// <exception cref="InvalidDataException">The text is not a JSON object, or is larger than 4 MiB.</exception>
    public static DocumentTemplate Parse(ReadOnlySpan<byte> utf8Json)
    {
        // A file saved by an editor on Windows may start with a byte order mark, which JSON does not allow.
        if (utf8Json.StartsWith<byte>([0xEF, 0xBB, 0xBF])) utf8Json = utf8Json[3..];
        if (utf8Json.Length > MaxBytes) throw new InvalidDataException($"The template is larger than {MaxBytes} bytes.");
        try
        {
            // The copy belongs to the template: the caller's buffer may change, and the parsed form outlives this call.
            using JsonDocument document = JsonDocument.Parse(utf8Json.ToArray(), new JsonDocumentOptions { MaxDepth = MaxJsonDepth });
            if (document.RootElement.ValueKind != JsonValueKind.Object) throw new InvalidDataException("Template, at $: a template is a JSON object.");
            CheckTexts(document.RootElement);
            return new DocumentTemplate(document.RootElement.Clone());
        }
        catch (JsonException e)
        {
            throw new InvalidDataException($"The template is not valid JSON (line {e.LineNumber + 1}, byte {e.BytePositionInLine + 1}).", e);
        }
    }

    /// <summary>
    /// Decodes every key and text once. JSON can spell half of a surrogate pair with an escape, which is
    /// not text; finding it here means that nothing read later can fail on it.
    /// </summary>
    private static void CheckTexts(JsonElement value)
    {
        try
        {
            switch (value.ValueKind)
            {
                case JsonValueKind.String:
                    _ = value.GetString();
                    break;
                case JsonValueKind.Array:
                    foreach (JsonElement item in value.EnumerateArray()) CheckTexts(item);
                    break;
                case JsonValueKind.Object:
                    foreach (JsonProperty property in value.EnumerateObject())
                    {
                        _ = property.Name;
                        CheckTexts(property.Value);
                    }
                    break;
            }
        }
        catch (InvalidOperationException e)
        {
            throw new InvalidDataException("The template holds a text that is not valid Unicode.", e);
        }
    }

    /// <summary>Reads a template from JSON text. See <see cref="Parse(ReadOnlySpan{byte})"/>.</summary>
    /// <exception cref="InvalidDataException">The text is not a JSON object, or is larger than 4 MiB.</exception>
    public static DocumentTemplate Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        // Checked before the text is encoded, so that a huge one costs nothing.
        if (json.Length > MaxBytes) throw new InvalidDataException($"The template is larger than {MaxBytes} bytes.");
        return Parse(Encoding.UTF8.GetBytes(json));
    }

    /// <summary>
    /// Makes a template from a document built in code: the starting point that tenants then adjust.
    /// Texts keep their placeholders, so write <c>"Invoice {{number}}"</c> where the data goes. Repeats and
    /// <c>"when"</c> have no element in code and are added to the JSON afterwards.
    /// </summary>
    /// <param name="document">The page set-up and the content. Its header, footer and overlays must be unset: they are code.</param>
    /// <param name="resources">Names for every font family, image and hyphenator the tree uses. A text style the resources do not name is defined in the template.</param>
    /// <exception cref="NotSupportedException">The tree holds something that is code and not data, such as a <see cref="Custom"/> element.</exception>
    /// <exception cref="ArgumentException">The tree uses an object the resources do not name, or a value a template cannot hold.</exception>
    public static DocumentTemplate From(FlowDocument document, TemplateResources resources) => From(document, null, null, resources);

    /// <summary>
    /// Makes a template from a document built in code, with a header and a footer given as elements. In
    /// their texts <c>{{page}}</c> and <c>{{pages}}</c> stand for the page number and the page count.
    /// </summary>
    /// <param name="document">The page set-up and the content. Its header, footer and overlays must be unset: they are code.</param>
    /// <param name="header">The element at the top of every page; null for none.</param>
    /// <param name="footer">The element at the bottom of every page; null for none.</param>
    /// <param name="resources">Names for every font family, image and hyphenator the tree uses. A text style the resources do not name is defined in the template.</param>
    /// <exception cref="NotSupportedException">The tree holds something that is code and not data, such as a <see cref="Custom"/> element.</exception>
    /// <exception cref="ArgumentException">The tree uses an object the resources do not name, or a value a template cannot hold.</exception>
    public static DocumentTemplate From(FlowDocument document, Element? header, Element? footer, TemplateResources resources)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(resources);
        // Twice: the first pass finds the styles that need a definition, the second writes them ahead of their use.
        var styles = new List<(string, TextStyle)>();
        var buffer = new ArrayBufferWriter<byte>();
        for (int pass = 0; pass < 2; pass++)
        {
            buffer.ResetWrittenCount();
            using var json = new Utf8JsonWriter(buffer);
            TemplateCodec.WriteDocument(document, header, footer, new TemplateOutput(json, resources, styles));
        }
        DocumentTemplate template = Parse(buffer.WrittenSpan);
        try
        {
            // What was written must also be readable, so a value the reader would refuse is found now.
            template.Validate(resources);
        }
        catch (InvalidDataException e)
        {
            throw new ArgumentException($"The document cannot be stored as a template. {e.Message}", nameof(document), e);
        }
        return template;
    }

    /// <summary>
    /// Checks the whole template against the resources without any data, as when a tenant saves one: every
    /// element is read, also those a <c>"when"</c> would leave out. Names of values cannot be checked, since
    /// only the data knows them; bind sample data to check those.
    /// </summary>
    /// <exception cref="InvalidDataException">The template has a mistake; the message says where.</exception>
    /// <exception cref="NotSupportedException">The template is of a newer format version than this library reads.</exception>
    public void Validate(TemplateResources resources)
    {
        ArgumentNullException.ThrowIfNull(resources);
        TemplateCodec.ReadDocument(_root, resources, null, null, null);
    }

    /// <summary>
    /// Fills the template with <paramref name="data"/> and gives the document to render. The content is
    /// built now; the header and the footer are built again for each page while rendering.
    /// </summary>
    /// <param name="resources">The fonts, styles, images and hyphenators the template names, made for the document it is rendered to.</param>
    /// <param name="data">The values for the placeholders and the lists for the repeats. Do not change it before the document is rendered.</param>
    /// <exception cref="InvalidDataException">The template has a mistake, or names a value, a font or an image that was not supplied; the message says where.</exception>
    /// <exception cref="NotSupportedException">The template is of a newer format version than this library reads.</exception>
    public FlowDocument Bind(TemplateResources resources, TemplateData data) => Bind(resources, data, null, null);

    /// <summary>
    /// Fills the template and adds what only code can draw: an overlay on every page, such as a watermark,
    /// and one on the last page, such as a payment slip in the space the template keeps free with
    /// <c>"lastPageReserve"</c>.
    /// </summary>
    /// <param name="resources">The fonts, styles, images and hyphenators the template names, made for the document it is rendered to.</param>
    /// <param name="data">The values for the placeholders and the lists for the repeats. Do not change it before the document is rendered.</param>
    /// <param name="pageOverlay">Becomes <see cref="FlowDocument.PageOverlay"/>; null for none.</param>
    /// <param name="lastPageOverlay">Becomes <see cref="FlowDocument.LastPageOverlay"/>; null for none.</param>
    /// <exception cref="InvalidDataException">The template has a mistake, or names a value, a font or an image that was not supplied; the message says where.</exception>
    /// <exception cref="NotSupportedException">The template is of a newer format version than this library reads.</exception>
    public FlowDocument Bind(TemplateResources resources, TemplateData data, Action<PdfCanvas, PageContext>? pageOverlay, Action<PdfCanvas, PageContext>? lastPageOverlay)
    {
        ArgumentNullException.ThrowIfNull(resources);
        ArgumentNullException.ThrowIfNull(data);
        return TemplateCodec.ReadDocument(_root, resources, data, pageOverlay, lastPageOverlay);
    }

    /// <summary>The template as indented JSON in UTF-8, with line feeds on every platform.</summary>
    public byte[] ToUtf8Json()
    {
        var buffer = new ArrayBufferWriter<byte>();
        // Letters outside ASCII are written as themselves: a template is read and edited by people.
        using (var json = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true, NewLine = "\n", Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, MaxDepth = MaxJsonDepth }))
            _root.WriteTo(json);
        return buffer.WrittenSpan.ToArray();
    }

    /// <summary>The template as indented JSON text.</summary>
    public string ToJson() => Encoding.UTF8.GetString(ToUtf8Json());
}
