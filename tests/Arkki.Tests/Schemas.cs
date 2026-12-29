using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// Whether a message follows the schema of its format, by xmllint. The schemas of Finvoice, the Estonian e-invoice and TEAPPSXML
/// are their publishers' own and are not in the repository: the job that validates fetches them (.github/workflows/ci.yml) and
/// names their directory in ARKKI_SCHEMAS. UBL and the Cross Industry Invoice have their schemas inside Mustang.
/// </summary>
internal static class Schemas
{
    public const string Finvoice = "Finvoice3.0.xsd", Estonian = "e-invoice_ver1.2.EN.xsd", Teapps = "teappsxmlv30_schema_invoices_0.xsd";

    public static void Validate(string name, byte[] xml, string schema)
    {
        string path = Path.Combine(Environment.GetEnvironmentVariable("ARKKI_SCHEMAS") ?? "", schema);
        if (!File.Exists(path))
        {
            Check($"{name}: follows its schema", false, $"Put {schema} in a directory and name the directory in ARKKI_SCHEMAS.");
            return;
        }
        // No network: a schema that sent the validator elsewhere would make the answer depend on that place.
        External.ProcessResult? result = External.RunOn("xmllint", xml, ".xml", "--noout", "--nonet", "--schema", path, "{file}");
        Check($"{name}: follows its schema", result is { Exit: 0 }, result?.Output ?? "Install xmllint (libxml2-utils) and put it on PATH.");
    }
}
