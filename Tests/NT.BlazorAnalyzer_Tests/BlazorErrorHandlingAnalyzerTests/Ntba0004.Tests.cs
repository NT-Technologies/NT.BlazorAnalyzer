using NT.BlazorAnalyzer.Support;

namespace NT.BlazorAnalyzer.BlazorErrorHandlingAnalyzerTests;

public sealed class Ntba0004Tests
{
    [Fact]
    public async Task DisposeMethod_WithOnlyTrivialCleanup_DoesNotReportNtba0004()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "DisposeComponent",
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.CloseElement();
                    """,
                razorMethods: """
                    public void Dispose()
                    {
                        Cleanup();
                    }

                    private void Cleanup()
                    {
                    }
                    """));

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0004");
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0002" && diagnostic.GetMessage().Contains("Method 'Dispose'", StringComparison.Ordinal));
    }

    [Fact]
    public async Task DisposeMethod_WithFailureProneHelperPath_ReportsNtba0004OnDispose()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "DisposeFailureComponent",
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.CloseElement();
                    """,
                razorMethods: """
                    public void Dispose()
                    {
                        DisposeCore();
                    }

                    private void DisposeCore()
                    {
                        ThrowNow();
                    }

                    private void ThrowNow()
                    {
                        throw new global::System.InvalidOperationException();
                    }
                    """));

        // Assert
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0004" && diagnostic.GetMessage().Contains("Dispose", StringComparison.Ordinal));
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0004" && diagnostic.GetMessage().Contains("DisposeCore", StringComparison.Ordinal));
    }

    [Fact]
    public async Task DisposeMethod_DelegatingToHandledHelper_DoesNotReportNtba0004()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "HandledDisposeComponent",
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.CloseElement();
                    """,
                razorMethods: """
                    private Logger Logger { get; } = new Logger();

                    public void Dispose() => DisposeCore();

                    private void DisposeCore()
                    {
                        try
                        {
                            ThrowNow();
                        }
                        catch (global::System.Exception ex)
                        {
                            Logger.LogError(ex);
                        }
                    }

                    private void ThrowNow()
                    {
                        throw new global::System.InvalidOperationException();
                    }

                    private sealed class Logger
                    {
                        public void LogError(global::System.Exception ex)
                        {
                        }
                    }
                    """));

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0004");
    }

    [Fact]
    public async Task JsObjectReferenceDisposeAsync_ReportsNtba0004AndNtba0005()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "DisposeInteropComponent",
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.CloseElement();
                    """,
                razorMethods: """
                    private global::Microsoft.JSInterop.IJSObjectReference Module => default!;

                    public async global::System.Threading.Tasks.ValueTask DisposeAsync()
                    {
                        await Module.DisposeAsync();
                    }
                    """));

        // Assert
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0004");
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0005");
    }

    [Fact]
    public async Task DisposeAsync_WithFinallyCleanupAndExpectedDisconnectHandling_DoesNotReportNtba0004()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "GuardedDisposeComponent",
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.CloseElement();
                    """,
                razorMethods: """
                    private global::Microsoft.JSInterop.IJSObjectReference? Module { get; set; }

                    public async global::System.Threading.Tasks.ValueTask DisposeAsync()
                    {
                        try
                        {
                            await DisposeAsyncCore();
                        }
                        finally
                        {
                            Module = null;
                            global::System.GC.SuppressFinalize(this);
                        }
                    }

                    private async global::System.Threading.Tasks.ValueTask DisposeAsyncCore()
                    {
                        if (Module is null)
                        {
                            return;
                        }

                        try
                        {
                            await Module.InvokeVoidAsync("dispose");
                            await Module.DisposeAsync();
                        }
                        catch (global::Microsoft.JSInterop.JSDisconnectedException)
                        {
                        }
                        finally
                        {
                            Module = null;
                        }
                    }
                    """));

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0004");
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0008");
    }
}
