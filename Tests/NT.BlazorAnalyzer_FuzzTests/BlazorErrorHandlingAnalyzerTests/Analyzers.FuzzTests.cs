using System.Text;

namespace NT.BlazorAnalyzer.BlazorErrorHandlingAnalyzerTests;

/// <summary>Any C# can be in a component while someone types: the analyzers finish without an exception, which the harness sees as AD0001.</summary>
internal static class AnalyzersFuzzTests
{
    // Concurrent analysis would make the same input take different paths, which libFuzzer cannot learn from.
    public static void Source(ReadOnlySpan<byte> data) =>
        AnalyzerTestHarness.GetDiagnosticsAsync([new SourceFile("Components/Page.razor.g.cs", Encoding.UTF8.GetString(data))], concurrentAnalysis: false).GetAwaiter().GetResult();
}
