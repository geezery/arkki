using Arkki.Pdf;

namespace Arkki.Samples.Showcase;

/// <summary>One document of the showcase.</summary>
/// <param name="Name">The file name without its ending.</param>
/// <param name="Title">What the document is.</param>
/// <param name="Shows">What of Arkki it shows.</param>
/// <param name="Source">The file that makes it, from the folder of this project.</param>
/// <param name="Uses">The features it uses, in the words the gallery is filtered by. <see cref="Tags"/> adds what the properties tell.</param>
/// <param name="Build">Makes it.</param>
public sealed record ShowcaseItem(string Name, string Title, string Shows, string Source, string[] Uses, Func<byte[]> Build)
{
    /// <summary>All features of the document, the standards it claims among them.</summary>
    public IReadOnlyList<string> Tags => [.. Uses, .. Accessible ? ["Accessible"] : (string[])[], .. Archive != PdfAProfile.None ? ["PDF/A"] : (string[])[]];

    /// <summary>False for a file that is new each time it is made: a signature and an encrypted file hold random bytes.</summary>
    public bool Reproducible { get; init; } = true;

    /// <summary>For a document made from a JSON template: the template and its data, from the folder of this project.</summary>
    public (string Template, string Data)? Json { get; init; }

    /// <summary>The document claims PDF/UA-1.</summary>
    public bool Accessible { get; init; }

    /// <summary>The PDF/A profile the document claims.</summary>
    public PdfAProfile Archive { get; init; }

    /// <summary>The document is a Factur-X hybrid invoice.</summary>
    public bool HybridInvoice { get; init; }

    /// <summary>The password that opens the document.</summary>
    public string? Password { get; init; }
}
