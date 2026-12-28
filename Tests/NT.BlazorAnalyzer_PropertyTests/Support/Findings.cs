using Microsoft.CodeAnalysis;

namespace NT.BlazorAnalyzer.Support;

/// <summary>Reads diagnostics in a form that stays the same when the source around them moves.</summary>
internal static class Findings
{
    /// <summary>Each diagnostic as its ID, message and the code it covers, sorted. The code is stripped of whitespace and <c>/* */</c> comments.</summary>
    public static async Task<string[]> AnalyzeAsync(SourceFile source, IReadOnlyDictionary<string, string>? options = null) =>
        await AnalyzeAsync([source], options: options);

    public static async Task<string[]> AnalyzeAsync(IReadOnlyList<SourceFile> sources, IEnumerable<AdditionalSourceFile>? additionalFiles = null, IReadOnlyDictionary<string, string>? options = null, bool concurrentAnalysis = true)
    {
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(sources, additionalFiles, options, concurrentAnalysis);
        return [.. diagnostics.Select(Describe).Order(StringComparer.Ordinal)];
    }

    private static string Describe(Diagnostic diagnostic)
    {
        var code = diagnostic.Location.SourceTree?.GetText().ToString(diagnostic.Location.SourceSpan) ?? string.Empty;
        return $"{diagnostic.Id} {diagnostic.GetMessage()} [{string.Concat(code.Replace("/* note */", string.Empty, StringComparison.Ordinal).Where(static character => !char.IsWhiteSpace(character)))}]";
    }
}
