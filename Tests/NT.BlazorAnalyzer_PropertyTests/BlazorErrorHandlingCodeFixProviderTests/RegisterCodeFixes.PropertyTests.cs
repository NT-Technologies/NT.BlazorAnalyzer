using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace NT.BlazorAnalyzer.BlazorErrorHandlingCodeFixProviderTests;

public sealed class RegisterCodeFixesPropertyTests
{
    [Theory]
    [InlineData("NTBA0003", "Wrap body in try/catch and log")]
    [InlineData("NTBA0004", "Wrap body in try/catch and log")]
    [InlineData("NTBA0005", "Wrap body in try/catch and log")]
    [InlineData("NTBA0006", "Guard with RendererInfo.IsInteractive")]
    [InlineData("NTBA0007", "Change return type to Task")]
    [InlineData("NTBA0008", "Log exception")]
    public async Task OfferedFix_CompilesKeepsCommentsAndClearsTheDiagnostic(string ruleId, string title)
    {
        await Component.Any.SampleAsync(async component =>
        {
            // Arrange
            var source = component.ToSource(component.RenderMembers(Component.CommentedBody));
            var before = await AnalyzerTestHarness.GetDiagnosticsAsync(source);

            foreach (var diagnostic in before.Where(diagnostic => diagnostic.Id == ruleId))
            {
                var actions = await CodeFixTestHarness.GetCodeActionsAsync(source.Path, source.Text, diagnostic, new BlazorErrorHandlingCodeFixProvider());
                if (actions.Count == 0)
                {
                    continue;
                }

                // Act
                var fixedText = await CodeFixTestHarness.ApplyCodeActionAsync(source.Path, source.Text, diagnostic, new BlazorErrorHandlingCodeFixProvider(), title);

                // Assert
                (await CodeFixTestHarness.GetCompilationErrorsAsync(source.Path, fixedText)).Should().BeEmpty();
                Notes(fixedText).Should().Contain(Notes(source.Text));

                var after = await AnalyzerTestHarness.GetDiagnosticsAsync(source with { Text = fixedText });
                Count(after, diagnostic).Should().Be(Count(before, diagnostic) - 1);
            }
        });
    }

    [Fact]
    public async Task ErrorContentFix_GivesTheRootBoundaryErrorContent()
    {
        await Markup.Content.SampleAsync(static async content =>
        {
            // Arrange
            var markup = $"<ErrorBoundary>{content}</ErrorBoundary>";
            var boundary = Analyze(markup).BoundaryRootLocation!.SourceSpan;
            var diagnostic = CodeFixTestHarness.CreateDiagnostic("NTBA0009", "Components/Page.razor", boundary.Start, boundary.Length);

            // Act
            var fixedMarkup = await CodeFixTestHarness.ApplyCodeActionAsync("Components/Page.razor", markup, diagnostic, new BlazorErrorHandlingCodeFixProvider(), "Add ErrorContent");

            // Assert
            Analyze(fixedMarkup).BoundaryRootHasErrorContent.Should().BeTrue();
        });
    }

    private static RazorMarkupAnalysis Analyze(string markup) =>
        RazorMarkupAnalyzer.Analyze(SourceText.From(markup), "Page.razor", ImmutableHashSet<string>.Empty);

    private static int Count(IEnumerable<Diagnostic> diagnostics, Diagnostic like) =>
        diagnostics.Count(diagnostic => diagnostic.Id == like.Id && diagnostic.GetMessage() == like.GetMessage());

    /// <summary>The comments and directives in the source, sorted.</summary>
    private static string[] Notes(string source) =>
    [
        .. CSharpSyntaxTree.ParseText(source).GetRoot().DescendantTrivia()
            .Where(static trivia => trivia.IsDirective || trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia))
            .Select(static trivia => trivia.ToString().Trim())
            .Order(StringComparer.Ordinal)
    ];
}
