using NT.BlazorAnalyzer.Support;

namespace NT.BlazorAnalyzer.BlazorErrorHandlingAnalyzerTests;

public sealed class Ntba0006Tests
{
    [Theory]
    [InlineData("JsLifecycleComponent", """
        private global::Microsoft.JSInterop.IJSRuntime JS => default!;

        protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
        {
            try
            {
                await JS.InvokeVoidAsync("doSomething");
            }
            catch (global::System.Exception)
            {
                throw;
            }
        }
        """)]
    [InlineData("UnrelatedGuardComponent", """
        private global::Microsoft.JSInterop.IJSRuntime JS => default!;
        private bool ready = true;

        protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
        {
            if (ready)
            {
                try
                {
                    await JS.InvokeVoidAsync("doSomething");
                }
                catch (global::System.Exception)
                {
                    throw;
                }
            }
        }
        """)]
    public async Task JsInteropInEarlyLifecycle_WithoutAnInteractivityGuard_ReportsNtba0006(string componentName, string razorMethods)
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: componentName,
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.CloseElement();
                    """,
                razorMethods: razorMethods));

        // Assert
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0006");
    }

    [Theory]
    [InlineData("GuardedJsLifecycleComponent", """
        private global::Microsoft.JSInterop.IJSRuntime JS => default!;
        private RenderInfo RendererInfo { get; } = new RenderInfo();

        protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
        {
            if (RendererInfo.IsInteractive)
            {
                try
                {
                    await JS.InvokeVoidAsync("doSomething");
                }
                catch (global::System.Exception)
                {
                    throw;
                }
            }
        }

        private sealed class RenderInfo
        {
            public bool IsInteractive { get; } = true;
        }
        """)]
    [InlineData("HelperGuardedJsLifecycleComponent", """
        private global::Microsoft.JSInterop.IJSRuntime JS => default!;
        private RenderInfo RendererInfo { get; } = new RenderInfo();

        protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
        {
            if (IsInteractiveRender())
            {
                try
                {
                    await JS.InvokeVoidAsync("doSomething");
                }
                catch (global::System.Exception)
                {
                    throw;
                }
            }
        }

        private bool IsInteractiveRender() => RendererInfo.IsInteractive;

        private sealed class RenderInfo
        {
            public bool IsInteractive { get; } = true;
        }
        """)]
    [InlineData("AssignedRenderModeGuardedComponent", """
        private global::Microsoft.JSInterop.IJSRuntime JS => default!;

        protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
        {
            if (AssignedRenderMode is not null)
            {
                try
                {
                    await JS.InvokeVoidAsync("doSomething");
                }
                catch (global::System.Exception)
                {
                    throw;
                }
            }
        }
        """)]
    [InlineData("GuardedHelperInvocationComponent", """
        private global::Microsoft.JSInterop.IJSRuntime JS => default!;
        private RenderInfo RendererInfo { get; } = new RenderInfo();

        protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
        {
            if (RendererInfo.IsInteractive)
            {
                await LoadClientStateAsync();
            }
        }

        private async global::System.Threading.Tasks.Task LoadClientStateAsync()
        {
            try
            {
                await JS.InvokeVoidAsync("doSomething");
            }
            catch (global::System.Exception)
            {
                throw;
            }
        }

        private sealed class RenderInfo
        {
            public bool IsInteractive { get; } = true;
        }
        """)]
    [InlineData("GuardClauseJsLifecycleComponent", """
        private global::Microsoft.JSInterop.IJSRuntime JS => default!;
        private RenderInfo RendererInfo { get; } = new RenderInfo();

        protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
        {
            if (!RendererInfo.IsInteractive)
            {
                return;
            }

            try
            {
                await JS.InvokeVoidAsync("doSomething");
            }
            catch (global::System.Exception)
            {
                throw;
            }
        }

        private sealed class RenderInfo
        {
            public bool IsInteractive { get; } = true;
        }
        """)]
    public async Task JsInteropInEarlyLifecycle_BehindAnInteractivityGuard_DoesNotReportNtba0006(string componentName, string razorMethods)
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: componentName,
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.CloseElement();
                    """,
                razorMethods: razorMethods));

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0006");
    }
}
