using Microsoft.CodeAnalysis.CodeFixes;
using NT.BlazorAnalyzer.Support;

namespace NT.BlazorAnalyzer.BlazorErrorHandlingCodeFixProviderTests;

public sealed class FixableDiagnosticIdsTests
{
    [Fact]
    public void Provider_AdvertisesSupportedDiagnostics_AndBatchFixAll()
    {
        // Arrange
        var provider = new BlazorErrorHandlingCodeFixProvider();

        // Act
        var fixableIds = provider.FixableDiagnosticIds.OrderBy(static id => id, StringComparer.Ordinal);
        var fixAllProvider = provider.GetFixAllProvider();

        // Assert
        fixableIds.Should().Equal(["NTBA0003", "NTBA0004", "NTBA0005", "NTBA0006", "NTBA0007", "NTBA0008", "NTBA0009"]);
        fixAllProvider.Should().BeSameAs(WellKnownFixAllProviders.BatchFixer);
    }

    [Fact]
    public async Task LayoutBoundaryDiagnostic_DoesNotOfferFix()
    {
        // Arrange
        const string source = """
            @inherits LayoutComponentBase
            <ErrorBoundary>
                @Body
                <ErrorContent>
                    <p>Error</p>
                </ErrorContent>
            </ErrorBoundary>
            """;

        var spanStart = source.IndexOf("ErrorBoundary", StringComparison.Ordinal);
        var diagnostic = CodeFixTestHarness.CreateDiagnostic("NTBA0010", "Components/MainLayout.razor", spanStart, "ErrorBoundary".Length);

        // Act
        var actions = await CodeFixTestHarness.GetCodeActionsAsync(
            path: "Components/MainLayout.razor",
            text: source,
            diagnostic,
            new BlazorErrorHandlingCodeFixProvider());

        // Assert
        actions.Should().BeEmpty();
    }
}
