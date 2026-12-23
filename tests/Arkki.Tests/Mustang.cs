using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// Mustang, the open validator of Factur-X and ZUGFeRD: it takes the invoice out of the PDF and checks it against the schemas and
/// the business rules of EN 16931, which veraPDF does not look at. Needs a command <c>mustang</c> on PATH that runs its jar.
/// </summary>
internal static class Mustang
{
    public static void Validate(string name, byte[] file, string extension = ".pdf")
    {
        var result = External.RunOn("mustang", file, extension, "--action", "validate", "--no-notices", "--source", "{file}");
        // The last summary is the verdict on the whole file; the ones before it are on its parts.
        string verdict = result?.StandardOutput is { } text && text.LastIndexOf("<summary", StringComparison.Ordinal) is >= 0 and var at ? text[at..] : "";
        Check($"{name}: Mustang finds the invoice valid", verdict.StartsWith("<summary status=\"valid\"", StringComparison.Ordinal), result?.Output ?? "Install Mustang-CLI and put a command mustang on PATH.");
    }
}
