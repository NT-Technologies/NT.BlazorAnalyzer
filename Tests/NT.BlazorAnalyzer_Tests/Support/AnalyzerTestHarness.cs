using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace NT.BlazorAnalyzer.Support;

internal static class AnalyzerTestHarness
{
    public static async Task<IReadOnlyList<Diagnostic>> GetDiagnosticsAsync(
        IEnumerable<SourceFile> sources,
        IEnumerable<AdditionalSourceFile>? additionalFiles = null,
        IReadOnlyDictionary<string, string>? globalOptions = null,
        bool concurrentAnalysis = true,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>? treeOptions = null)
    {
        var compilation = CreateCompilation(sources);
        var analyzers = ImmutableArray.Create<DiagnosticAnalyzer>(new BlazorErrorHandlingAnalyzer(), new BackgroundFailureAnalyzer());
        var analyzerOptions = new AnalyzerOptions(
            additionalFiles?
                .Select(static file => (AdditionalText)new InMemoryAdditionalText(file.Path, file.Text))
                .ToImmutableArray() ??
            ImmutableArray<AdditionalText>.Empty,
            new InMemoryAnalyzerConfigOptionsProvider(globalOptions ?? new Dictionary<string, string>(), treeOptions));
        var compilationWithAnalyzers = compilation.WithAnalyzers(analyzers, new CompilationWithAnalyzersOptions(analyzerOptions, null, concurrentAnalysis, logAnalyzerExecutionTime: false, reportSuppressedDiagnostics: false));
        var diagnostics = await compilationWithAnalyzers.GetAnalyzerDiagnosticsAsync();

        // An analyzer exception surfaces as AD0001; tests that filter by rule ID would otherwise hide a crash.
        diagnostics.Should().NotContain(static diagnostic => diagnostic.Id == "AD0001");

        return diagnostics
            .OrderBy(static diagnostic => diagnostic.Id, StringComparer.Ordinal)
            .ThenBy(static diagnostic => diagnostic.Location.GetLineSpan().Path, StringComparer.Ordinal)
            .ThenBy(static diagnostic => diagnostic.Location.GetLineSpan().StartLinePosition.Line)
            .ToArray();
    }

    public static Task<IReadOnlyList<Diagnostic>> GetDiagnosticsAsync(params SourceFile[] sources) =>
        GetDiagnosticsAsync((IEnumerable<SourceFile>)sources, additionalFiles: null);

    /// <summary>The distinct rule IDs reported for the sources.</summary>
    public static async Task<HashSet<string>> GetRuleIdsAsync(IEnumerable<SourceFile> sources, IEnumerable<AdditionalSourceFile>? files = null, IReadOnlyDictionary<string, string>? options = null) =>
        [.. (await GetDiagnosticsAsync(sources, files, options)).Select(static diagnostic => diagnostic.Id)];

    /// <summary>The distinct rule IDs reported for an interactive component with these members.</summary>
    public static Task<HashSet<string>> GetRuleIdsAsync(string razorMethods, IReadOnlyDictionary<string, string>? options = null, params SourceFile[] extra) =>
        GetRuleIdsAsync([TestComponentSources.CreateInteractiveComponent("Loader", TestComponentSources.EmptyRenderTree, razorMethods), .. extra], null, options);

    public static CSharpCompilation CreateCompilation(IEnumerable<SourceFile> sources)
    {
        var parseOptions = new CSharpParseOptions(LanguageVersion.Preview);
        var syntaxTrees = sources.Select(source =>
            CSharpSyntaxTree.ParseText(
                text: SourceText.From(source.Text),
                options: parseOptions,
                path: source.Path));

        return CSharpCompilation.Create(
            assemblyName: "NT.BlazorAnalyzer_Tests.Generated",
            syntaxTrees: syntaxTrees,
            references: PlatformReferences.All,
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true));
    }
}
