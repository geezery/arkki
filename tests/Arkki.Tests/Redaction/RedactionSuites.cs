namespace Arkki.Tests;

/// <summary>The redaction suites, run together by the full test run and alone with --redaction.</summary>
internal static class RedactionSuites
{
    public static void Run()
    {
        RedactionTextTests.Run();
        RedactionLeakTests.Run();
        RedactionPathTests.Run();
        RedactionImageTests.Run();
        RedactionHostileTests.Run();
        RedactionCorpusTests.Run();
    }
}
