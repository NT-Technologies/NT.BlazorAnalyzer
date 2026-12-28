using NT.BlazorAnalyzer.Support;

namespace NT.BlazorAnalyzer.BlazorErrorHandlingCodeFixProviderTests;

public sealed class LogExceptionFixTests
{
    private const string LogExceptionTitle = "Log exception";

    [Fact]
    public async Task CatchWithoutLoggingDiagnostic_OffersLogExceptionFix()
    {
        // Arrange
        const string source = """
            namespace TestComponents;

            public partial class Counter
            {
                private void HandleClick()
                {
                    try
                    {
                        DoWork();
                    }
                    catch (global::System.Exception)
                    {
                    }
                }

                private void DoWork()
                {
                }
            }
            """;

        var spanStart = source.IndexOf("catch", StringComparison.Ordinal);
        var diagnostic = CodeFixTestHarness.CreateDiagnostic("NTBA0008", "Components/Counter.razor.cs", spanStart, "catch".Length);

        // Act
        var updatedSource = await CodeFixTestHarness.ApplyCodeActionAsync(
            path: "Components/Counter.razor.cs",
            text: source,
            diagnostic,
            new BlazorErrorHandlingCodeFixProvider(),
            title: "Log exception");

        // Assert
        updatedSource.Should().Contain("catch (global::System.Exception exception)");
        updatedSource.Should().Contain("Logger.LogError(exception, \"HandleClick failed.\");");
        updatedSource.Should().Contain("using Microsoft.Extensions.Logging;");
        updatedSource.Should().NotContain("throw;");
    }

    [Fact]
    public async Task CatchWithoutLoggingDiagnostic_DoesNotOfferFix_WhenCatchAlreadyRethrows()
    {
        // Arrange
        const string source = """
            namespace TestComponents;

            public partial class Counter
            {
                private void HandleClick()
                {
                    try
                    {
                        DoWork();
                    }
                    catch (global::System.Exception)
                    {
                        throw;
                    }
                }

                private void DoWork()
                {
                }
            }
            """;

        var spanStart = source.IndexOf("catch", StringComparison.Ordinal);
        var diagnostic = CodeFixTestHarness.CreateDiagnostic("NTBA0008", "Components/Counter.razor.cs", spanStart, "catch".Length);

        // Act
        var actions = await CodeFixTestHarness.GetCodeActionsAsync(
            path: "Components/Counter.razor.cs",
            text: source,
            diagnostic,
            new BlazorErrorHandlingCodeFixProvider());

        // Assert
        actions.Should().BeEmpty();
    }

    [Fact]
    public async Task LogExceptionFix_NoLoggingReference_OffersNothingForCatch()
    {
        // Arrange
        const string source = """
            namespace TestComponents;

            public partial class Counter : global::Microsoft.AspNetCore.Components.ComponentBase
            {
                private void HandleClick()
                {
                    try
                    {
                        DoWork();
                    }
                    catch
                    {
                    }
                }

                private void DoWork()
                {
                }
            }
            """;

        // Act
        var actions = await CodeFixTestHarness.GetCodeActionsAsync(CodeFixTestHarness.ComponentPath, source, CodeFixTestHarness.DiagnosticAt(source, "NTBA0008", "catch"), new BlazorErrorHandlingCodeFixProvider(), includeLogging: false);

        // Assert
        actions.Should().BeEmpty();
    }

    [Fact]
    public async Task LogExceptionFix_BareCatch_GainsExceptionVariableAndCompiles()
    {
        // Arrange
        const string source = """
            namespace TestComponents;

            public partial class Counter : global::Microsoft.AspNetCore.Components.ComponentBase
            {
                private void HandleClick()
                {
                    try
                    {
                        DoWork();
                    }
                    catch
                    {
                    }
                }

                private void DoWork()
                {
                }
            }
            """;
        var diagnostic = CodeFixTestHarness.DiagnosticAt(source, "NTBA0008", "catch");

        // Act
        var updatedSource = await CodeFixTestHarness.ApplyCodeActionAsync(CodeFixTestHarness.ComponentPath, source, diagnostic, new BlazorErrorHandlingCodeFixProvider(), LogExceptionTitle);

        // Assert
        updatedSource.Should().MatchRegex(@"catch\s*\(global::System\.Exception exception\)");
        updatedSource.Should().Contain("Logger.LogError(exception, \"HandleClick failed.\");");
        (await CodeFixTestHarness.GetCompilationErrorsAsync(CodeFixTestHarness.ComponentPath, source)).Should().BeEmpty();
        (await CodeFixTestHarness.GetCompilationErrorsAfterFixAsync(CodeFixTestHarness.ComponentPath, source, diagnostic, new BlazorErrorHandlingCodeFixProvider(), LogExceptionTitle)).Should().BeEmpty();
    }

    [Fact]
    public async Task LogExceptionFix_NamedCatch_ReusesExistingVariableAndType()
    {
        // Arrange
        const string source = """
            using System;

            namespace TestComponents;

            public partial class Counter : global::Microsoft.AspNetCore.Components.ComponentBase
            {
                private void HandleClick()
                {
                    try
                    {
                        DoWork();
                    }
                    catch (Exception ex)
                    {
                    }
                }

                private void DoWork()
                {
                }
            }
            """;
        var diagnostic = CodeFixTestHarness.DiagnosticAt(source, "NTBA0008", "catch");

        // Act
        var updatedSource = await CodeFixTestHarness.ApplyCodeActionAsync(CodeFixTestHarness.ComponentPath, source, diagnostic, new BlazorErrorHandlingCodeFixProvider(), LogExceptionTitle);

        // Assert
        updatedSource.Should().Contain("catch (Exception ex)");
        updatedSource.Should().Contain("Logger.LogError(ex, \"HandleClick failed.\");");
        updatedSource.Should().NotContain("global::System.Exception exception");
        (await CodeFixTestHarness.GetCompilationErrorsAfterFixAsync(CodeFixTestHarness.ComponentPath, source, diagnostic, new BlazorErrorHandlingCodeFixProvider(), LogExceptionTitle)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("catch // ignored on purpose")]
    [InlineData("catch (Exception) // ignored on purpose")]
    public async Task LogExceptionFix_KeepsTheCommentAfterTheCatch(string clause)
    {
        // Arrange
        var source = $$"""
            using System;

            namespace TestComponents;

            public class Counter : global::Microsoft.AspNetCore.Components.ComponentBase
            {
                private void HandleClick()
                {
                    try { }
                    {{clause}}
                    { }
                }
            }
            """;
        var diagnostic = CodeFixTestHarness.DiagnosticAt(source, "NTBA0008", "catch");

        // Act
        var updatedSource = await CodeFixTestHarness.ApplyCodeActionAsync(CodeFixTestHarness.ComponentPath, source, diagnostic, new BlazorErrorHandlingCodeFixProvider(), LogExceptionTitle);

        // Assert
        updatedSource.Should().Contain("Exception exception) // ignored on purpose");
    }
}
