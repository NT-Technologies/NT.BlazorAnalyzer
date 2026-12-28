using System.Text;

namespace NT.BlazorAnalyzer.BlazorErrorHandlingCodeFixProviderTests;

/// <summary>A fix may decline any C# the analyzers report on, but it never throws, neither when it is offered nor when it is applied.</summary>
internal static class RegisterCodeFixesFuzzTests
{
    public static void EveryOfferedFix(ReadOnlySpan<byte> data) => RunAsync(Encoding.UTF8.GetString(data)).GetAwaiter().GetResult();

    private static async Task RunAsync(string source)
    {
        var provider = new BlazorErrorHandlingCodeFixProvider();
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync([new SourceFile(CodeFixTestHarness.ComponentPath, source)], concurrentAnalysis: false);

        // NTBA0009 is fixed in Razor markup, not in the generated C#.
        foreach (var diagnostic in diagnostics.Where(diagnostic => provider.FixableDiagnosticIds.Contains(diagnostic.Id) && diagnostic.Id != "NTBA0009"))
        {
            foreach (var action in await CodeFixTestHarness.GetCodeActionsAsync(CodeFixTestHarness.ComponentPath, source, diagnostic, provider))
            {
                await action.GetOperationsAsync(CancellationToken.None);
            }
        }
    }
}
