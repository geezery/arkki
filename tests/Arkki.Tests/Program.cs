using Arkki.Tests;

if (args is ["--api-docs"])
{
    ApiReference.Write();
    return 0;
}

if (args is ["--scenarios"])
{
    AuditScenarios.Print();
    return 0;
}

if (args is ["--update-docs"])
{
    DocSnippets.Update();
    return 0;
}

if (args is ["--update-showcase"])
{
    ShowcaseTests.Write();
    return 0;
}

if (args is ["--pdfa"])
{
    PdfA3bTests.Run(validate: true);
    PdfAProfileTests.Run(validate: true);
    PdfUATests.Run(validate: true);
    ObjectStreamTests.Run(validate: true);
    XmpTests.Run(validate: true);
    FacturXTests.Run(validate: true);
    TableStripeTests.Archival(validate: true);
    ReportSampleTests.Run(validate: true);
    InvoiceRenderTests.Run(validate: true);
    ShowcaseTests.Run(validate: true);
    Console.WriteLine($"{Assert.Passed} passed, {Assert.Failed} failed");
    return Assert.Failed == 0 ? 0 : 1;
}

if (args is ["--perf"])
{
    PerformanceTests.Run(full: true);
    Console.WriteLine($"{Assert.Passed} passed, {Assert.Failed} failed");
    return Assert.Failed == 0 ? 0 : 1;
}

if (args is ["--redaction"])
{
    RedactionSuites.Run();
    Console.WriteLine($"{Assert.Passed} passed, {Assert.Failed} failed, {External.Skipped} external checks skipped");
    return Assert.Failed == 0 ? 0 : 1;
}

// Library
Code128Tests.Run();
BarcodeTests.Run();
Itf14Tests.Run();
DataMatrixTests.Run();
Pdf417Tests.Run();
BarcodeDecodeTests.Run();
TrueTypeFontTests.Run();
CffSubsetTests.Run();
ShapingTests.Run();
FontCoverageTests.Run();
LayoutTests.Run();
CanvasPathTests.Run();
NumberStyleTests.Run();
SpanAndBreakTests.Run();
RowStyleTests.Run();
RichTextTests.Run();
TextFlowTests.Run();
KeepAndSpaceTests.Run();
DocumentGapTests.Run();
ColumnTests.Run();
DrawOnTests.Run();
FieldElementTests.Run();
TextFeatureTests.Run();
FallbackFontTests.Run();
LastResortTests.Run();
TableFlowTests.Run();
TableColumnTests.Run();
TableGroupTests.Run();
TableStripeTests.Run();
SectionTests.Run();
LayoutDiagnosticsTests.Run();
BreakNoteTests.Run();
LayoutPlacesTests.Run();
TemplateTests.Run();
TemplateDataTests.Run();
TemplatePartTests.Run();
TemplateFieldTests.Run();
TemplateNumberTests.Run();
ImageFitTests.Run();
ImagePlacementTests.Run();
SigningTests.Run();
VisibleSignatureTests.Run();
LongTermTests.Run();
RevocationTests.Run();
SignatureTrapTests.Run();
SignedFormFillTests.Run();
FieldLockTests.Run();
LaterChangesTests.Run();
SecurityClaimTests.Run();
FuzzTests.Run();
SmallFileTrapTests.Run();
TemplateFuzzTests.Run();
ProductionTests.Run();
PerformanceTests.Run();
ValidationTests.Run();
ReadmeTests.Run();
ApiReference.Run();
DocSnippets.Run();
PdfDocumentTests.Run();
CorpusTests.Run();
PdfA3bTests.Run();
PdfAProfileTests.Run();
XmpTests.Run();
TaggedPdfTests.Run();
CanvasTagTests.Run();
PdfUATests.Run();
PdfReaderTests.Run();
ReaderLimitTests.Run();
AttachmentAndBookmarkTests.Run();
NavigationTests.Run();
AnnotationTests.Run();
ActiveContentTests.Run();
MergeTests.Run();
PageGraphicTests.Run();
StampNameTests.Run();
TextExtractionTests.Run();
TextPositionTests.Run();
TextSearchTests.Run();
FileSizeTests.Run();
ImageTests.Run();
EditingTests.Run();
FormTests.Run();
FormChoiceTests.Run();
FormFlattenTests.Run();
FormFontTests.Run();
EncryptionTests.Run();
WriterTrapTests.Run();
ObjectStreamTests.Run();

// The Finvoice sample
BankBarcodeTests.Run();
PaymentQrTests.Run();
PaymentFormatTests.Run();
FinvoiceReaderTests.Run();
InvoiceTextsTests.Run();
InvoiceRenderTests.Run();

// The Factur-X sample
FacturXTests.Run();

// The report sample
ReportSampleTests.Run();
FeatureExampleTests.Run();
ShowcaseTests.Run();

// Secure redaction
RedactionSuites.Run();

// The house rules that can be read off the source
SourceRuleTests.Run();

if (Environment.GetEnvironmentVariable("ARKKI_REQUIRE_EXTERNAL") == "1" && External.Skipped > 0)
    Assert.Check("required external checks were not skipped", false, $"{External.Skipped} skipped; see the tool diagnostics above.");

Console.WriteLine($"{Assert.Passed} passed, {Assert.Failed} failed, {External.Skipped} external checks skipped");
return Assert.Failed == 0 ? 0 : 1;
