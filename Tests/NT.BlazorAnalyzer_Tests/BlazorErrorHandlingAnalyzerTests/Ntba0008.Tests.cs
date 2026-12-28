using NT.BlazorAnalyzer.Support;

namespace NT.BlazorAnalyzer.BlazorErrorHandlingAnalyzerTests;

public sealed class Ntba0008Tests
{
    [Fact]
    public async Task LifecycleMethod_WithSwallowedCatch_ReportsOnlyNtba0008()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "SwallowedLifecycleComponent",
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.CloseElement();
                    """,
                razorMethods: """
                    private DataService Service { get; } = new();

                    protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
                    {
                        try
                        {
                            await Service.LoadAsync();
                        }
                        catch (global::System.Exception)
                        {
                        }
                    }

                    private sealed class DataService
                    {
                        public global::System.Threading.Tasks.Task LoadAsync() => new global::System.Net.Http.HttpClient().GetStringAsync("https://example.test/data");
                    }
                    """));

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0003");
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0008");
    }

    [Fact]
    public async Task DisposeMethod_WithSwallowedCatch_ReportsOnlyNtba0008()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "SwallowedDisposeComponent",
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.CloseElement();
                    """,
                razorMethods: """
                    public void Dispose()
                    {
                        try
                        {
                            ThrowNow();
                        }
                        catch (global::System.Exception)
                        {
                        }
                    }

                    private void ThrowNow()
                    {
                        throw new global::System.InvalidOperationException();
                    }
                    """));

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0004");
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0008");
    }

    [Fact]
    public async Task JsInteropWithSwallowedCatch_ReportsOnlyNtba0008()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "SwallowedJsInteropComponent",
                renderTreeStatements: """
                    __builder.OpenElement(0, "button");
                    __builder.AddAttribute(1, "onclick", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create<global::Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this, HandleClick));
                    __builder.CloseElement();
                    """,
                razorMethods: """
                    private global::Microsoft.JSInterop.IJSRuntime JS => default!;

                    private async global::System.Threading.Tasks.Task HandleClick()
                    {
                        try
                        {
                            await JS.InvokeVoidAsync("doSomething");
                        }
                        catch (global::System.Exception)
                        {
                        }
                    }
                    """));

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0005");
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0008");
    }

    [Fact]
    public async Task CatchWithoutLogging_ReportsNtba0008()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "CatchComponent",
                renderTreeStatements: """
                    __builder.OpenElement(0, "button");
                    __builder.AddAttribute(1, "onclick", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create<global::Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this, HandleClick));
                    __builder.CloseElement();
                    """,
                razorMethods: """
                    private void HandleClick()
                    {
                        try
                        {
                            ThrowNow();
                        }
                        catch (global::System.Exception)
                        {
                        }
                    }

                    private void ThrowNow()
                    {
                        throw new global::System.InvalidOperationException();
                    }
                    """));

        // Assert
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0008");
    }

    [Fact]
    public async Task CatchWithLogging_DoesNotReportNtba0008()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "LoggedCatchComponent",
                renderTreeStatements: """
                    __builder.OpenElement(0, "button");
                    __builder.AddAttribute(1, "onclick", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create<global::Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this, HandleClick));
                    __builder.CloseElement();
                    """,
                razorMethods: """
                    private Logger Logger { get; } = new Logger();

                    private void HandleClick()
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
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0008");
    }

    [Theory]
    [InlineData("ConsoleCatchComponent", """
        private void HandleClick()
        {
            try
            {
                ThrowNow();
            }
            catch (global::System.Exception ex)
            {
                global::System.Console.WriteLine(ex.Message);
            }
        }

        private void ThrowNow()
        {
            throw new global::System.InvalidOperationException();
        }
        """)]
    [InlineData("LoggerCatchComponent", """
        private global::Microsoft.Extensions.Logging.ILogger Logger => default!;

        private void HandleClick()
        {
            try
            {
                ThrowNow();
            }
            catch (global::System.Exception)
            {
                Logger.BeginScope("scope");
            }
        }

        private void ThrowNow()
        {
            throw new global::System.InvalidOperationException();
        }
        """)]
    [InlineData("LoggerMessageOnlyComponent", """
        private global::Microsoft.Extensions.Logging.ILogger Logger => default!;

        private void HandleClick()
        {
            try
            {
                ThrowNow();
            }
            catch (global::System.Exception ex)
            {
                Logger.LogError(ex.Message);
            }
        }

        private void ThrowNow()
        {
            throw new global::System.InvalidOperationException();
        }
        """)]
    public async Task CatchThatDoesNotPassTheException_StillReportsNtba0008(string componentName, string razorMethods)
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: componentName,
                renderTreeStatements: TestComponentSources.CreateButtonRenderTree("HandleClick"),
                razorMethods: razorMethods));

        // Assert
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0008");
    }

    [Fact]
    public async Task CatchCallingTelemetryHelperByIdentifier_DoesNotReportNtba0008()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "TelemetryCatchComponent",
                renderTreeStatements: TestComponentSources.CreateButtonRenderTree("HandleClick"),
                razorMethods: """
                    private void HandleClick()
                    {
                        try
                        {
                            ThrowNow();
                        }
                        catch (global::System.Exception ex)
                        {
                            CaptureException(ex);
                        }
                    }

                    private void ThrowNow()
                    {
                        throw new global::System.InvalidOperationException();
                    }

                    private void CaptureException(global::System.Exception ex)
                    {
                    }
                    """));

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0008");
    }

    [Theory]
    [InlineData("_error = string.Empty;")]
    [InlineData("_error = \"\";")]
    public async Task CatchThatOnlyResetsStringState_IsStillSilent(string catchBody)
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Loader",
                renderTreeStatements: "",
                razorMethods: $$"""
                    private string? _error;

                    private void Load()
                    {
                        try
                        {
                            _error = null;
                        }
                        catch (global::System.Exception)
                        {
                            {{catchBody}}
                        }
                    }
                    """));

        // Assert
        diagnostics.Should().Contain(static diagnostic => diagnostic.Id == "NTBA0008");
    }
}
