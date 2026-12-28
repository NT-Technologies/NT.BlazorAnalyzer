using NT.BlazorAnalyzer.Support;

namespace NT.BlazorAnalyzer.BlazorErrorHandlingCodeFixProviderTests;

public sealed class ErrorContentFixTests
{
    [Fact]
    public async Task MissingErrorContentDiagnostic_OffersRazorMarkupFix()
    {
        // Arrange
        const string source = """
            @rendermode InteractiveServer
            <ErrorBoundary>
                <button @onclick="HandleClick">Click</button>
            </ErrorBoundary>
            """;

        var spanStart = source.IndexOf("ErrorBoundary", StringComparison.Ordinal);
        var diagnostic = CodeFixTestHarness.CreateDiagnostic("NTBA0009", "Components/Counter.razor", spanStart, "ErrorBoundary".Length);

        // Act
        var updatedSource = await CodeFixTestHarness.ApplyCodeActionAsync(
            path: "Components/Counter.razor",
            text: source,
            diagnostic,
            new BlazorErrorHandlingCodeFixProvider(),
            title: "Add ErrorContent");

        // Assert
        updatedSource.Should().Contain("<ErrorContent>");
        updatedSource.Should().Contain("<p>Something went wrong. Please try again.</p>");
        updatedSource.Should().Contain("</ErrorContent>");
    }

    [Fact]
    public async Task MissingErrorContentDiagnostic_OffersRazorMarkupFix_ForNestedBoundaryWithQuotedAttribute_AndCrLf()
    {
        // Arrange
        const string source = "@rendermode InteractiveServer\r\n<ErrorBoundary Title=\"1 > 0\">\r\n    <ErrorBoundary>\r\n        <button @onclick=\"HandleClick\">Click</button>\r\n    </ErrorBoundary>\r\n</ErrorBoundary>\r\n";

        var spanStart = source.IndexOf("<ErrorBoundary Title", StringComparison.Ordinal) + 1;
        var diagnostic = CodeFixTestHarness.CreateDiagnostic("NTBA0009", "Components/Counter.razor", spanStart, "ErrorBoundary".Length);

        // Act
        var updatedSource = await CodeFixTestHarness.ApplyCodeActionAsync(
            path: "Components/Counter.razor",
            text: source,
            diagnostic,
            new BlazorErrorHandlingCodeFixProvider(),
            title: "Add ErrorContent");

        // Assert
        updatedSource.Should().Contain("\r\n");
        updatedSource.Should().Contain("<ErrorContent>");
        updatedSource.Should().Contain("<p>Something went wrong. Please try again.</p>");
        updatedSource.Should().Contain("</ErrorContent>");
        updatedSource.Should().Contain("<ErrorBoundary>\r\n        <button @onclick=\"HandleClick\">Click</button>\r\n    </ErrorBoundary>");
    }

    [Fact]
    public async Task MissingErrorContentDiagnostic_DoesNotOfferFix_ForSelfClosingBoundary()
    {
        // Arrange
        const string source = """
            @rendermode InteractiveServer
            <ErrorBoundary />
            """;

        var spanStart = source.IndexOf("ErrorBoundary", StringComparison.Ordinal);
        var diagnostic = CodeFixTestHarness.CreateDiagnostic("NTBA0009", "Components/Counter.razor", spanStart, "ErrorBoundary".Length);

        // Act
        var actions = await CodeFixTestHarness.GetCodeActionsAsync(
            path: "Components/Counter.razor",
            text: source,
            diagnostic,
            new BlazorErrorHandlingCodeFixProvider());

        // Assert
        actions.Should().BeEmpty();
    }

    [Fact]
    public async Task MissingErrorContentDiagnostic_DoesNotOfferFix_ForUnmatchedBoundary()
    {
        // Arrange
        const string source = """
            @rendermode InteractiveServer
            <ErrorBoundary>
                <button @onclick="HandleClick">Click</button>
            """;

        var spanStart = source.IndexOf("ErrorBoundary", StringComparison.Ordinal);
        var diagnostic = CodeFixTestHarness.CreateDiagnostic("NTBA0009", "Components/Counter.razor", spanStart, "ErrorBoundary".Length);

        // Act
        var actions = await CodeFixTestHarness.GetCodeActionsAsync(
            path: "Components/Counter.razor",
            text: source,
            diagnostic,
            new BlazorErrorHandlingCodeFixProvider());

        // Assert
        actions.Should().BeEmpty();
    }

    [Theory]
    [InlineData("@* </ErrorBoundary> *@")]
    [InlineData("<!-- <ErrorBoundary> -->")]
    [InlineData("@if (a < b) { <p>x</p> }")]
    public async Task MissingErrorContentDiagnostic_InsertsBeforeTheRealClosingTag(string content)
    {
        // Arrange
        var source = $"<ErrorBoundary>{content}</ErrorBoundary>";

        // Act
        var updatedSource = await CodeFixTestHarness.ApplyCodeActionAsync(
            path: "Components/Counter.razor",
            text: source,
            CodeFixTestHarness.CreateDiagnostic("NTBA0009", "Components/Counter.razor", 1, "ErrorBoundary".Length),
            new BlazorErrorHandlingCodeFixProvider(),
            title: "Add ErrorContent");

        // Assert
        updatedSource.Should().StartWith($"<ErrorBoundary>{content}\n    <ErrorContent>").And.EndWith("</ErrorContent></ErrorBoundary>");
    }
}
