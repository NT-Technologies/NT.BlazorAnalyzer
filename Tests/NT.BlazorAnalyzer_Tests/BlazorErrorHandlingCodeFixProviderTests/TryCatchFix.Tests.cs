using NT.BlazorAnalyzer.Support;

namespace NT.BlazorAnalyzer.BlazorErrorHandlingCodeFixProviderTests;

public sealed class TryCatchFixTests
{
    private const string TryCatchTitle = "Wrap body in try/catch and log";

    [Fact]
    public async Task LifecycleDiagnostic_WrapsBodyAndInjectsLogger_WhenComponentHasNoLogger()
    {
        // Arrange
        const string source = """
            namespace TestComponents;

            public partial class Counter
            {
                protected override void OnInitialized()
                {
                    DoWork();
                }

                private void DoWork()
                {
                }
            }
            """;

        // Act
        var updatedSource = await ApplyTryCatchFixAsync(source, "NTBA0003", "OnInitialized");

        // Assert
        updatedSource.Should().Contain("catch (global::System.Exception exception)");
        updatedSource.Should().Contain("Logger.LogError(exception, \"OnInitialized failed.\");");
        updatedSource.Should().Contain("Microsoft.AspNetCore.Components.Inject]");
        updatedSource.Should().Contain("ILogger<Counter> Logger { get; set; } = default!;");
        updatedSource.Should().Contain("using Microsoft.Extensions.Logging;");
        updatedSource.Should().NotContain("throw;");
    }

    [Fact]
    public async Task LifecycleDiagnostic_UsesExistingLogger_AndUnusedExceptionName()
    {
        // Arrange
        const string source = """
            using Microsoft.Extensions.Logging;

            namespace TestComponents;

            public partial class Counter
            {
                private readonly ILogger<Counter> _logger = default!;

                public void Dispose()
                {
                    var exception = 1;
                    Cleanup(exception);
                }

                private void Cleanup(int value)
                {
                }
            }
            """;

        // Act
        var updatedSource = await ApplyTryCatchFixAsync(source, "NTBA0004", "Dispose");

        // Assert
        updatedSource.Should().Contain("catch (global::System.Exception caughtException)");
        updatedSource.Should().Contain("_logger.LogError(caughtException, \"Dispose failed.\");");
        updatedSource.Should().NotContain("Inject");
        updatedSource.Split("using Microsoft.Extensions.Logging;").Length.Should().Be(2);
    }

    [Fact]
    public async Task JsInteropDiagnostic_WrapsExpressionBodiedAsyncMethod()
    {
        // Arrange
        const string source = """
            namespace TestComponents;

            public partial class Counter
            {
                private global::Microsoft.JSInterop.IJSRuntime JS => default!;

                private async global::System.Threading.Tasks.Task HandleClick() => await JS.InvokeVoidAsync("doSomething");
            }
            """;

        // Act
        var updatedSource = await ApplyTryCatchFixAsync(source, "NTBA0005", "HandleClick");

        // Assert
        updatedSource.Should().Contain("private async global::System.Threading.Tasks.Task HandleClick()");
        updatedSource.Should().Contain("await JS.InvokeVoidAsync(\"doSomething\");");
        updatedSource.Should().Contain("Logger.LogError(exception, \"HandleClick failed.\");");
    }

    [Theory]
    [InlineData("protected override global::System.Threading.Tasks.Task OnInitializedAsync() => global::System.Threading.Tasks.Task.CompletedTask;", "OnInitializedAsync")]
    [InlineData("private int OnInitialized() => 1;", "OnInitialized")]
    [InlineData("private int Logger => 0; protected override void OnInitialized() { }", "OnInitialized")]
    public async Task TryCatchFix_IsNotOffered_WhenCatchCannotContainFailureOrLoggerNameIsTaken(string member, string methodName)
    {
        // Arrange
        var source = $$"""
            namespace TestComponents;

            public partial class Counter
            {
                {{member}}
            }
            """;

        var spanStart = source.IndexOf(methodName, StringComparison.Ordinal);

        // Act
        var actions = await CodeFixTestHarness.GetCodeActionsAsync(
            path: "Components/Counter.razor.cs",
            text: source,
            CodeFixTestHarness.CreateDiagnostic("NTBA0003", "Components/Counter.razor.cs", spanStart, methodName.Length),
            new BlazorErrorHandlingCodeFixProvider());

        // Assert
        actions.Should().BeEmpty();
    }

    [Fact]
    public async Task TryCatchFix_PicksAnExceptionNameThatIsNotAlreadyUsed()
    {
        // Arrange
        const string source = """
            using Microsoft.Extensions.Logging;

            namespace TestComponents;

            public partial class Counter
            {
                private readonly ILogger<Counter> _logger = default!;

                public void Dispose()
                {
                    var exception = 1;
                    var caughtException = 2;
                    Cleanup(exception + caughtException);
                }

                private void Cleanup(int value)
                {
                }
            }
            """;

        // Act
        var updatedSource = await ApplyTryCatchFixAsync(source, "NTBA0004", "Dispose");

        // Assert
        updatedSource.Should().Contain("catch (global::System.Exception caughtException2)");
        updatedSource.Should().Contain("_logger.LogError(caughtException2, \"Dispose failed.\");");
    }

    [Fact]
    public async Task TryCatchFix_ReusesProtectedBaseLogger_AndDoesNotInjectOne()
    {
        // Arrange
        const string source = """
            using Microsoft.Extensions.Logging;

            namespace TestComponents;

            public class BaseComponent : global::Microsoft.AspNetCore.Components.ComponentBase
            {
                protected ILogger<BaseComponent> BaseLogger { get; } = default!;
            }

            public partial class Counter : BaseComponent
            {
                protected override void OnInitialized()
                {
                    DoWork();
                }

                private void DoWork()
                {
                }
            }
            """;

        // Act
        var updatedSource = await ApplyTryCatchFixAsync(source, "NTBA0003", "OnInitialized");

        // Assert
        updatedSource.Should().Contain("BaseLogger.LogError(exception, \"OnInitialized failed.\");");
        updatedSource.Should().NotContain("Inject]");
        (await CodeFixTestHarness.GetCompilationErrorsAfterFixAsync(CodeFixTestHarness.ComponentPath, source, CodeFixTestHarness.DiagnosticAt(source, "NTBA0003", "OnInitialized"), new BlazorErrorHandlingCodeFixProvider(), TryCatchTitle)).Should().BeEmpty();
    }

    [Fact]
    public async Task TryCatchFix_InjectsLogger_WhenBaseLoggerIsPrivate()
    {
        // Arrange
        const string source = """
            namespace TestComponents;

            public class BaseComponent : global::Microsoft.AspNetCore.Components.ComponentBase
            {
                private global::Microsoft.Extensions.Logging.ILogger<BaseComponent> HiddenLogger { get; } = default!;
            }

            public partial class Counter : BaseComponent
            {
                protected override void OnInitialized()
                {
                    DoWork();
                }

                private void DoWork()
                {
                }
            }
            """;

        // Act
        var updatedSource = await ApplyTryCatchFixAsync(source, "NTBA0003", "OnInitialized");

        // Assert
        updatedSource.Should().Contain("Logger.LogError(exception, \"OnInitialized failed.\");");
        updatedSource.Should().NotContain("HiddenLogger.LogError");
        updatedSource.Should().Contain("ILogger<Counter> Logger { get; set; } = default!;");
    }

    [Fact]
    public async Task TryCatchFix_InjectsLogger_WhenLoggingNamespaceIsImported()
    {
        // Arrange
        const string source = """
            using Microsoft.Extensions.Logging;

            namespace TestComponents;

            public partial class Counter : global::Microsoft.AspNetCore.Components.ComponentBase
            {
                protected override void OnInitialized()
                {
                    DoWork();
                }

                private void DoWork()
                {
                }
            }
            """;

        // Act
        var updatedSource = await ApplyTryCatchFixAsync(source, "NTBA0003", "OnInitialized");

        // Assert
        updatedSource.Should().Contain("ILogger<Counter> Logger { get; set; } = default!;");
    }

    [Fact]
    public async Task TryCatchFix_ReusesMemberTypedExactlyILogger()
    {
        // Arrange
        const string source = """
            using Microsoft.Extensions.Logging;

            namespace TestComponents;

            public partial class Counter : global::Microsoft.AspNetCore.Components.ComponentBase
            {
                private readonly ILogger _log = default!;

                protected override void OnInitialized()
                {
                    DoWork();
                }

                private void DoWork()
                {
                }
            }
            """;

        // Act
        var updatedSource = await ApplyTryCatchFixAsync(source, "NTBA0003", "OnInitialized");

        // Assert
        updatedSource.Should().Contain("_log.LogError(exception, \"OnInitialized failed.\");");
        updatedSource.Should().NotContain("Inject]");
    }

    [Theory]
    [InlineData("private async void HandleClick() { await global::System.Threading.Tasks.Task.CompletedTask; }", "HandleClick")]
    [InlineData("private async global::System.Threading.Tasks.ValueTask LoadAsync() { await global::System.Threading.Tasks.Task.CompletedTask; }", "LoadAsync")]
    public async Task TryCatchFix_WrapsAwaitInsideTry_ForAsyncVoidAndAsyncValueTask(string member, string methodName)
    {
        // Arrange
        var source = $$"""
            namespace TestComponents;

            public partial class Counter : global::Microsoft.AspNetCore.Components.ComponentBase
            {
                {{member}}
            }
            """;

        // Act
        var updatedSource = await ApplyTryCatchFixAsync(source, "NTBA0003", methodName);

        // Assert
        var tryIndex = updatedSource.IndexOf("try", StringComparison.Ordinal);
        var awaitIndex = updatedSource.IndexOf("await global::System.Threading.Tasks.Task.CompletedTask;", StringComparison.Ordinal);
        var catchIndex = updatedSource.IndexOf("catch (global::System.Exception exception)", StringComparison.Ordinal);
        awaitIndex.Should().BeInRange(tryIndex + 1, catchIndex - 1);
        updatedSource.Should().Contain($"Logger.LogError(exception, \"{methodName} failed.\");");
    }

    [Fact]
    public async Task TryCatchFix_ProducesCompilableCode_ForAsyncVoidAndInjectedLogger()
    {
        // Arrange
        const string source = """
            namespace TestComponents;

            public partial class Counter : global::Microsoft.AspNetCore.Components.ComponentBase
            {
                private async void HandleClick()
                {
                    await global::System.Threading.Tasks.Task.CompletedTask;
                }
            }
            """;

        // The source compiles before the fix, so any error afterwards comes from the fix.
        (await CodeFixTestHarness.GetCompilationErrorsAsync(CodeFixTestHarness.ComponentPath, source)).Should().BeEmpty();

        // Act
        var errors = await CodeFixTestHarness.GetCompilationErrorsAfterFixAsync(CodeFixTestHarness.ComponentPath, source, CodeFixTestHarness.DiagnosticAt(source, "NTBA0003", "HandleClick"), new BlazorErrorHandlingCodeFixProvider(), TryCatchTitle);

        // Assert
        errors.Should().BeEmpty();
    }

    [Fact]
    public async Task TryCatchFix_ProducesCompilableCode_ForExpressionBodyWithExistingLogger()
    {
        // Arrange
        const string source = """
            using Microsoft.Extensions.Logging;

            namespace TestComponents;

            public partial class Counter : global::Microsoft.AspNetCore.Components.ComponentBase
            {
                private readonly ILogger<Counter> _logger = default!;

                private void Cleanup() => Run();

                private void Run()
                {
                }
            }
            """;

        // The source compiles before the fix, so any error afterwards comes from the fix.
        (await CodeFixTestHarness.GetCompilationErrorsAsync(CodeFixTestHarness.ComponentPath, source)).Should().BeEmpty();

        // Act
        var errors = await CodeFixTestHarness.GetCompilationErrorsAfterFixAsync(CodeFixTestHarness.ComponentPath, source, CodeFixTestHarness.DiagnosticAt(source, "NTBA0004", "Cleanup"), new BlazorErrorHandlingCodeFixProvider(), TryCatchTitle);

        // Assert
        errors.Should().BeEmpty();
    }

    [Fact]
    public async Task TryCatchFix_UsesClosedGenericLoggerType_ForGenericComponent()
    {
        // Arrange
        const string source = """
            namespace TestComponents;

            public partial class Counter<T> : global::Microsoft.AspNetCore.Components.ComponentBase
            {
                protected override void OnInitialized()
                {
                    DoWork();
                }

                private void DoWork()
                {
                }
            }
            """;

        // Act
        var updatedSource = await ApplyTryCatchFixAsync(source, "NTBA0003", "OnInitialized");

        // Assert
        updatedSource.Should().Contain("ILogger<Counter<T>> Logger { get; set; } = default!;");
        (await CodeFixTestHarness.GetCompilationErrorsAfterFixAsync(CodeFixTestHarness.ComponentPath, source, CodeFixTestHarness.DiagnosticAt(source, "NTBA0003", "OnInitialized"), new BlazorErrorHandlingCodeFixProvider(), TryCatchTitle)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task LoggingFixes_AreOfferedOnlyWhenLoggingIsReferenced(bool includeLogging, int expectedActions)
    {
        // Arrange
        const string source = """
            namespace TestComponents;

            public partial class Counter : global::Microsoft.AspNetCore.Components.ComponentBase
            {
                protected override void OnInitialized()
                {
                    DoWork();
                }

                private void DoWork()
                {
                }
            }
            """;

        // Act
        var actions = await CodeFixTestHarness.GetCodeActionsAsync(
            CodeFixTestHarness.ComponentPath,
            source,
            CodeFixTestHarness.DiagnosticAt(source, "NTBA0003", "OnInitialized"),
            new BlazorErrorHandlingCodeFixProvider(),
            includeLogging);

        // Assert
        actions.Count.Should().Be(expectedActions);
    }

    [Theory]
    [InlineData("{ // start\n#region work\nDoWork();\n// end\n#endregion\n}", "// start", "// end", "#endregion")]
    [InlineData("=> /* why */ throw new global::System.InvalidOperationException(); // after", "/* why */", "// after")]
    public async Task TryCatchFix_KeepsCommentsAndDirectives(string body, params string[] kept)
    {
        // Arrange
        var source = $$"""
            namespace TestComponents;

            public class Counter : global::Microsoft.AspNetCore.Components.ComponentBase
            {
                protected override void OnInitialized() {{body}}

                private void DoWork() { }
            }
            """;
        var diagnostic = CodeFixTestHarness.DiagnosticAt(source, "NTBA0003", "OnInitialized");

        // Act
        var updatedSource = await CodeFixTestHarness.ApplyCodeActionAsync(CodeFixTestHarness.ComponentPath, source, diagnostic, new BlazorErrorHandlingCodeFixProvider(), TryCatchTitle);
        var errors = await CodeFixTestHarness.GetCompilationErrorsAfterFixAsync(CodeFixTestHarness.ComponentPath, source, diagnostic, new BlazorErrorHandlingCodeFixProvider(), TryCatchTitle);

        // Assert
        updatedSource.Should().ContainAll(kept);
        errors.Should().BeEmpty();
    }

    private static Task<string> ApplyTryCatchFixAsync(string source, string diagnosticId, string methodName)
    {
        var spanStart = source.IndexOf(methodName, StringComparison.Ordinal);
        return CodeFixTestHarness.ApplyCodeActionAsync(
            path: "Components/Counter.razor.cs",
            text: source,
            CodeFixTestHarness.CreateDiagnostic(diagnosticId, "Components/Counter.razor.cs", spanStart, methodName.Length),
            new BlazorErrorHandlingCodeFixProvider(),
            title: "Wrap body in try/catch and log");
    }
}
