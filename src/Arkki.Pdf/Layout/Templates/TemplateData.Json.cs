using System.Text;
using System.Text.Json;

namespace Arkki.Pdf.Layout;

// The data of a template read from JSON.
public sealed partial class TemplateData
{
    /// <summary>
    /// Reads the data from UTF-8 JSON, such as the answer of a web service or a file next to the template. The keys of
    /// the object are the names:
    /// <code>
    /// { "number": "1187", "customer": { "name": "Maija" }, "lines": [ { "name": "Machining", "total": 258.00 } ] }
    /// </code>
    /// A text is a text, and a list of objects is a list for <c>"repeat"</c>. An object inside an object gives its values
    /// under names with a point, here <c>{{customer.name}}</c>. A number is a number, for
    /// <c>{{total:money}}</c>; without a format it prints as it is written in the JSON. Null and false are empty texts and true is the text "true", so
    /// <c>"when"</c> works with a yes or no. <see cref="Set(string, string)"/> adds to what was read or replaces it.
    /// </summary>
    /// <exception cref="InvalidDataException">
    /// The text is not a JSON object, a key cannot be used as a name or comes twice, or a list holds something other than
    /// objects. The message says where, as a JSON path.
    /// </exception>
    public static TemplateData Parse(ReadOnlySpan<byte> utf8Json)
    {
        // A file saved by an editor on Windows may start with a byte order mark, which JSON does not allow.
        if (utf8Json.StartsWith<byte>([0xEF, 0xBB, 0xBF])) utf8Json = utf8Json[3..];
        try
        {
            using JsonDocument document = JsonDocument.Parse(utf8Json.ToArray());
            return Read(document.RootElement, "$");
        }
        catch (JsonException e)
        {
            throw new InvalidDataException($"The template data is not valid JSON (line {e.LineNumber + 1}, byte {e.BytePositionInLine + 1}).", e);
        }
        // JSON can spell half of a surrogate pair with an escape, which is not text.
        catch (InvalidOperationException e)
        {
            throw new InvalidDataException("The template data holds a text that is not valid Unicode.", e);
        }
    }

    /// <summary>Reads the data from JSON text. See <see cref="Parse(ReadOnlySpan{byte})"/>.</summary>
    /// <exception cref="InvalidDataException">As for <see cref="Parse(ReadOnlySpan{byte})"/>.</exception>
    public static TemplateData Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        return Parse(Encoding.UTF8.GetBytes(json));
    }

    private static TemplateData Read(JsonElement json, string path)
    {
        if (json.ValueKind != JsonValueKind.Object) throw Error(path, "must be an object with the values by name.");
        var data = new TemplateData();
        data.Fill(json, path, "");
        return data;
    }

    private void Fill(JsonElement json, string path, string prefix)
    {
        foreach (JsonProperty property in json.EnumerateObject())
        {
            string name = prefix + property.Name, at = $"{path}.{property.Name}";
            if (property.Value.ValueKind == JsonValueKind.Object)
            {
                Fill(property.Value, at, name + ".");
                continue;
            }
            if (_values.ContainsKey(name)) throw Error(at, $"'{name}' is there already.");
            try
            {
                if (property.Value.ValueKind == JsonValueKind.Array) Set(name, property.Value.EnumerateArray().Select((item, i) => Read(item, $"{at}[{i}]")));
                else if (property.Value.ValueKind == JsonValueKind.Number && property.Value.TryGetDecimal(out decimal number))
                    Set(name, new TemplateNumber(number, property.Value.GetRawText()));
                else Set(name, TextOf(property.Value));
            }
            catch (ArgumentException e)
            {
                throw Error(at, e.Message, e);
            }
        }
    }

    private static string TextOf(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString()!,
        // One too large to be an amount: it still prints as it is written.
        JsonValueKind.Number => value.GetRawText(),
        JsonValueKind.True => "true",
        _ => "",
    };

    private static InvalidDataException Error(string path, string message, Exception? inner = null) => new($"Template data, at {path}: {message}", inner);
}
