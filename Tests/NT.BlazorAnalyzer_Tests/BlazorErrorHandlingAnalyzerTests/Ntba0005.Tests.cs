using NT.BlazorAnalyzer.Support;

namespace NT.BlazorAnalyzer.BlazorErrorHandlingAnalyzerTests;

public sealed class Ntba0005Tests
{
    [Fact]
    public async Task JsInteropWithoutTryCatch_ReportsNtba0005()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "JsInteropComponent",
                renderTreeStatements: """
                    __builder.OpenElement(0, "button");
                    __builder.AddAttribute(1, "onclick", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create<global::Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this, HandleClick));
                    __builder.CloseElement();
                    """,
                razorMethods: """
                    private global::Microsoft.JSInterop.IJSRuntime JS => default!;

                    private async global::System.Threading.Tasks.Task HandleClick()
                    {
                        await JS.InvokeVoidAsync("doSomething");
                    }
                    """));

        // Assert
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0005");
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0002" && diagnostic.GetMessage().Contains("HandleClick", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("LoggedJsInteropComponent", """
        private global::Microsoft.JSInterop.IJSRuntime JS => default!;
        private Logger Logger { get; } = new Logger();

        private async global::System.Threading.Tasks.Task HandleClick()
        {
            try
            {
                await JS.InvokeVoidAsync("doSomething");
            }
            catch (global::System.Exception ex)
            {
                Logger.LogError(ex);
            }
        }

        private sealed class Logger
        {
            public void LogError(global::System.Exception ex)
            {
            }
        }
        """)]
    [InlineData("DelegatedJsInteropComponent", """
        private global::Microsoft.JSInterop.IJSRuntime JS => default!;
        private Logger Logger { get; } = new Logger();

        private global::System.Threading.Tasks.Task HandleClick() => InvokeJsSafelyAsync();

        private async global::System.Threading.Tasks.Task InvokeJsSafelyAsync()
        {
            try
            {
                await JS.InvokeVoidAsync("doSomething");
            }
            catch (global::System.Exception ex)
            {
                Logger.LogError(ex);
            }
        }

        private sealed class Logger
        {
            public void LogError(global::System.Exception ex)
            {
            }
        }
        """)]
    [InlineData("UnrelatedInvokeComponent", """
        private Helper LocalHelper { get; } = new Helper();

        private async global::System.Threading.Tasks.Task HandleClick()
        {
            await LocalHelper.InvokeVoidAsync("doSomething");
        }

        private sealed class Helper
        {
            public global::System.Threading.Tasks.Task InvokeVoidAsync(string identifier)
                => global::System.Threading.Tasks.Task.CompletedTask;
        }
        """)]
    public async Task HandledOrUnrelatedInvokeVoidAsync_DoesNotReportNtba0005(string componentName, string razorMethods)
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: componentName,
                renderTreeStatements: """
                    __builder.OpenElement(0, "button");
                    __builder.AddAttribute(1, "onclick", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create<global::Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this, HandleClick));
                    __builder.CloseElement();
                    """,
                razorMethods: razorMethods));

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0005");
    }

    [Fact]
    public async Task DisposeAsyncCatchingJsDisconnectedException_DoesNotReportNtba0005()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "DisconnectedDisposeComponent",
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.CloseElement();
                    """,
                razorMethods: """
                    private global::Microsoft.JSInterop.IJSObjectReference Module => default!;

                    public async global::System.Threading.Tasks.ValueTask DisposeAsync()
                    {
                        try
                        {
                            await Module.DisposeAsync();
                        }
                        catch (global::Microsoft.JSInterop.JSDisconnectedException)
                        {
                        }
                    }
                    """));

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0005");
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0008");
    }
}
