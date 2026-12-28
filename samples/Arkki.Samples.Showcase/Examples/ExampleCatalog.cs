using Arkki.Pdf;

namespace Arkki.Samples.Showcase;

/// <summary>The examples whose result is text and not a document, each run on a document of the showcase.</summary>
public static class ExampleCatalog
{
    public static IReadOnlyList<(string Name, Func<string> Run)> Items { get; } =
    [
        ("Everything a file says about itself", () => ReadingExample.Examine(BoardPack.Build())),
        ("The fields of a form", () => ReadingExample.Examine(InspectionProtocol.Build())),
        ("A locked file without its password", () => ReadingExample.Examine(LabReport.BuildEncrypted())),
        ("A locked file with its password", () => ReadingExample.Examine(LabReport.BuildEncrypted(), LabReport.Password)),
        ("The message inside an invoice, read back", () => ReadingExample.ReadInvoice(FinnishInvoice.Build()) + ReadingExample.ReadInvoice(CountryInvoice.BuildGermany())),
        ("One invoice in every format", ModelInvoice.EveryFormat),
        ("Finding a text and what stands beside it", () => ReadingExample.Find(LabReport.Build(), "ferritin")),
        ("One file for each page", () => string.Join("\n", PagesExample.Separate(Agreement.Build()).Select(f => $"{f.Key} {f.Value.Length} bytes")) + "\n"),
        ("Pages in another order", () => ReadingExample.Examine(PagesExample.Rearrange(Agreement.Build(), Certificate.Build()))),
        ("Pages as pictures", () => PictureExample.Look(AnnualReport.Build(), new Dictionary<string, byte[]>())),
        ("A thumbnail and a letterhead", () => $"{PictureExample.Thumbnail(LabReport.Build(), 160)?.Length > 0}, {PictureExample.Letterhead(LabReport.Build(), 120).Length > 0}\n"),
        ("What changed between two versions", () => PictureExample.Changes(LabReport.Build(), LabReport.BuildRedacted())),
        ("The tags of a file, checked", () => ReadingExample.Tags(BoardPack.Build()) + ReadingExample.Tags(LabReport.Build()) + ReadingExample.Tags(Catalogue.Build())),
        ("What a document holds", () => PagesExample.Contents(AnnualReport.Document())),
        ("What a hybrid invoice adds", () => PagesExample.Contents(CountryInvoice.GermanDocument())),
        ("What a redaction removed", () => PagesExample.RedactionReport(LabReport.Build(), "Eero Nieminen", "131052-308T")),
        ("Why the pages broke where they did", LayoutExample.Explain),
        ("A layout as a template", LayoutExample.AsTemplate),
        ("What a font can write", () => LayoutExample.Fonts("Пётр Лебедев, 5 €")),
        ("An amount in every language", () => LayoutExample.Numbers(-1234.5m)),
        ("Barcode numbers", LayoutExample.Codes),
        ("A table tagged by hand", () => ReadingExample.Examine(LayoutExample.TableByHand())),
        ("Checking the signatures of an agreement", () => SignatureExample.CheckAsync(Agreement.BuildSigned(), []).GetAwaiter().GetResult()),
    ];
}
