using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace NT.BlazorAnalyzer.Support;

internal static class CodeFixTestHarness
{
    public const string ComponentPath = "Components/Counter.razor.cs";

    /// <summary>A diagnostic on the first occurrence of <paramref name="token"/> in the component's source.</summary>
    public static Diagnostic DiagnosticAt(string source, string id, string token) =>
        CreateDiagnostic(id, ComponentPath, source.IndexOf(token, StringComparison.Ordinal), token.Length);

    public static Diagnostic CreateDiagnostic(string id, string path, int start, int length)
    {
        var descriptor = new DiagnosticDescriptor(
            id,
            id,
            id,
            "Reliability",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true);
        var text = SourceText.From(new string(' ', start + length + 1));
        var span = new TextSpan(start, length);
        return Diagnostic.Create(descriptor, Location.Create(path, span, text.Lines.GetLinePositionSpan(span)));
    }

    public static async Task<IReadOnlyList<CodeAction>> GetCodeActionsAsync(
        string path,
        string text,
        Diagnostic diagnostic,
        CodeFixProvider codeFixProvider,
        bool includeLogging = true)
    {
        var document = CreateProject(path, text, includeLogging).Documents.Single();
        return await RegisterAsync(document, diagnostic, codeFixProvider);
    }

    public static async Task<string> ApplyCodeActionAsync(
        string path,
        string text,
        Diagnostic diagnostic,
        CodeFixProvider codeFixProvider,
        string title,
        bool includeLogging = true)
    {
        var updatedDocument = await ApplyAsync(path, text, diagnostic, codeFixProvider, title, includeLogging);
        return (await updatedDocument.GetTextAsync()).ToString();
    }

    /// <summary>Applies the fix, compiles the updated document, and returns its compilation errors.</summary>
    public static async Task<IReadOnlyList<string>> GetCompilationErrorsAfterFixAsync(
        string path,
        string text,
        Diagnostic diagnostic,
        CodeFixProvider codeFixProvider,
        string title)
    {
        var updatedDocument = await ApplyAsync(path, text, diagnostic, codeFixProvider, title, includeLogging: true);
        return await GetErrorsAsync(updatedDocument.Project);
    }

    /// <summary>Compiles the unmodified document; used as the control for a compile round-trip.</summary>
    public static Task<IReadOnlyList<string>> GetCompilationErrorsAsync(string path, string text) =>
        GetErrorsAsync(CreateProject(path, text, includeLogging: true));

    private static async Task<IReadOnlyList<string>> GetErrorsAsync(Project project)
    {
        var compilation = await project.GetCompilationAsync();
        return compilation!.GetDiagnostics()
            .Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .Select(static diagnostic => diagnostic.ToString())
            .ToArray();
    }

    private static async Task<List<CodeAction>> RegisterAsync(Document document, Diagnostic diagnostic, CodeFixProvider codeFixProvider)
    {
        var actions = new List<CodeAction>();
        var context = new CodeFixContext(
            document,
            diagnostic,
            (action, _) => actions.Add(action),
            CancellationToken.None);

        await codeFixProvider.RegisterCodeFixesAsync(context);
        return actions;
    }

    private static async Task<Document> ApplyAsync(string path, string text, Diagnostic diagnostic, CodeFixProvider codeFixProvider, string title, bool includeLogging)
    {
        var document = CreateProject(path, text, includeLogging).Documents.Single();
        var actions = await RegisterAsync(document, diagnostic, codeFixProvider);
        var action = actions.Should().ContainSingle(candidate => candidate.Title == title).Subject;
        var operations = await action.GetOperationsAsync(CancellationToken.None);
        var changedSolution = operations.OfType<ApplyChangesOperation>().Single().ChangedSolution;
        return changedSolution.GetDocument(document.Id)!;
    }

    private static Project CreateProject(string path, string text, bool includeLogging)
    {
        var workspace = new AdhocWorkspace();
        var projectId = ProjectId.CreateNewId();
        var solution = workspace.CurrentSolution.AddProject(
            projectId,
            "CodeFixTests",
            "CodeFixTests",
            LanguageNames.CSharp);

        solution = solution
            .WithProjectParseOptions(projectId, new CSharpParseOptions(LanguageVersion.Preview))
            .WithProjectCompilationOptions(projectId, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            .WithProjectMetadataReferences(projectId, includeLogging ? PlatformReferences.All : PlatformReferences.WithoutLogging);

        var documentId = DocumentId.CreateNewId(projectId);
        solution = solution.AddDocument(documentId, Path.GetFileName(path), SourceText.From(text), filePath: path);
        return solution.GetProject(projectId)!;
    }
}
