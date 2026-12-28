using Microsoft.CodeAnalysis;
using NT.BlazorAnalyzer.Support;

namespace NT.BlazorAnalyzer.BlazorErrorHandlingAnalyzerTests;

public sealed class CatchHandlingTests
{
    private const string HttpCall = "new global::System.Net.Http.HttpClient().GetStringAsync(\"https://example.test\")";

    [Fact]
    // A disconnect-only catch keeps the circuit-gone case quiet, but a JSException from the script still escapes.
    public async Task OnAfterRenderAsync_CatchingOnlyJsDisconnectedException_ReportsUnhandledJsFailure_ButNotSwallowedCatch()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "DisconnectedRenderComponent",
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.CloseElement();
                    """,
                razorMethods: """
                    private global::Microsoft.JSInterop.IJSRuntime JS => default!;

                    protected override async global::System.Threading.Tasks.Task OnAfterRenderAsync(bool firstRender)
                    {
                        await base.OnAfterRenderAsync(firstRender);
                        try
                        {
                            if (firstRender)
                            {
                                await JS.InvokeVoidAsync("initialize");
                            }
                        }
                        catch (global::Microsoft.JSInterop.JSDisconnectedException)
                        {
                        }
                    }
                    """));

        // Assert
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0003" || diagnostic.Id == "NTBA0005");
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0008");
    }

    [Fact]
    // Import* extensions on IJSRuntime are JS interop; a failed module import is a JSException the disconnect-only catch misses.
    public async Task OnAfterRenderAsync_CatchingOnlyDisconnectFromJsRuntimeImportExtension_ReportsUnhandledJsFailure_ButNotSwallowedCatch()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "ImportExtensionComponent",
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.CloseElement();
                    """,
                razorMethods: """
                    private global::Microsoft.JSInterop.IJSRuntime JS => default!;

                    protected override async global::System.Threading.Tasks.Task OnAfterRenderAsync(bool firstRender)
                    {
                        try
                        {
                            await JS.ImportModuleAsync();
                        }
                        catch (global::Microsoft.JSInterop.JSDisconnectedException)
                        {
                        }
                    }
                    """),
            new SourceFile(
                "JsRuntimeExtensions.cs",
                """
                namespace TestComponents;

                internal static class JsRuntimeExtensions
                {
                    public static global::System.Threading.Tasks.ValueTask<global::Microsoft.JSInterop.IJSObjectReference> ImportModuleAsync(this global::Microsoft.JSInterop.IJSRuntime jsRuntime) =>
                        new(default(global::Microsoft.JSInterop.IJSObjectReference)!);
                }
                """));

        // Assert
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0003" || diagnostic.Id == "NTBA0005");
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0008");
    }

    [Fact]
    public async Task JsDisconnectedCatch_DoesNotHandleUnrelatedLifecycleFailure()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "PartiallyHandledRenderComponent",
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.CloseElement();
                    """,
                razorMethods: """
                    private global::Microsoft.JSInterop.IJSRuntime JS => default!;
                    private DataService Service { get; } = new();

                    protected override async global::System.Threading.Tasks.Task OnAfterRenderAsync(bool firstRender)
                    {
                        try
                        {
                            await Service.LoadAsync();
                            await JS.InvokeVoidAsync("initialize");
                        }
                        catch (global::Microsoft.JSInterop.JSDisconnectedException)
                        {
                        }
                    }

                    private sealed class DataService
                    {
                        public global::System.Threading.Tasks.Task LoadAsync() => global::System.Threading.Tasks.Task.CompletedTask;
                    }
                    """));

        // Assert
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0003");
    }

    [Theory]
    [InlineData("catch (global::System.Exception) { throw; }", true, false)]
    [InlineData("catch (global::System.Exception exception) { await DispatchExceptionAsync(exception); }", false, false)]
    [InlineData("catch (global::System.Exception exception) { global::System.Console.Error.WriteLine(exception); }", false, false)]
    [InlineData("catch (global::System.OperationCanceledException) { }", true, false)]
    [InlineData("catch (global::System.Threading.Tasks.TaskCanceledException) { }", true, false)]
    [InlineData("catch (global::System.Exception) when (global::System.Threading.CancellationToken.None.IsCancellationRequested) { }", true, false)]
    [InlineData("catch (global::Microsoft.JSInterop.JSDisconnectedException) { }", true, false)]
    [InlineData("catch (global::System.Exception) { }", false, true)]
    [InlineData("catch (global::System.Exception exception) { global::System.Console.Error.WriteLine(exception); throw; }", true, false)]
    [InlineData("catch (global::System.InvalidOperationException) { }", false, false)]
    public async Task LifecycleCatch_ReportsHandlingAndObservabilityIndependently(string catchClause, bool expectsNtba0003, bool expectsNtba0008)
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "LifecycleComponent",
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.CloseElement();
                    """,
                razorMethods: $$"""
                    private DataService Service { get; } = new();

                    protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
                    {
                        try
                        {
                            await Service.LoadAsync();
                        }
                        {{catchClause}}
                    }

                    private sealed class DataService
                    {
                        public global::System.Threading.Tasks.Task LoadAsync() => new global::System.Net.Http.HttpClient().GetStringAsync("https://example.test/data");
                    }
                    """));

        // Assert
        diagnostics.Any(static diagnostic => diagnostic.Id == "NTBA0003").Should().Be(expectsNtba0003);
        diagnostics.Any(static diagnostic => diagnostic.Id == "NTBA0008").Should().Be(expectsNtba0008);
    }

    [Fact]
    public async Task EventHandler_WithOnlyRethrowingCatch_ReportsNtba0002()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Counter",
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
                            throw new global::System.InvalidOperationException();
                        }
                        catch (global::System.Exception)
                        {
                            throw;
                        }
                    }
                    """));

        // Assert
        diagnostics.Should().Contain(static diagnostic => diagnostic.Id == "NTBA0002");
        diagnostics.Should().NotContain(static diagnostic => diagnostic.Id == "NTBA0008");
    }

    [Theory]
    [InlineData("DisposeAsyncCore", "", false)]
    [InlineData("ReleaseModuleAsync", "await module.DisposeAsync();", false)]
    [InlineData("ReleaseModuleAsync", "", true)]
    public async Task JsCleanupSwallowingOnlyDisconnects_FollowsDocumentedDisposalPattern(string helperName, string disposeModule, bool expectsDiagnostic)
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Editor",
                renderTreeStatements: TestComponentSources.EmptyRenderTree,
                razorMethods: $$"""
                    private global::Microsoft.JSInterop.IJSObjectReference? module;

                    public async global::System.Threading.Tasks.ValueTask DisposeAsync()
                    {
                        await {{helperName}}();
                    }

                    private async global::System.Threading.Tasks.ValueTask {{helperName}}()
                    {
                        if (module is null)
                        {
                            return;
                        }

                        try
                        {
                            await module.InvokeVoidAsync("onDispose");
                            {{disposeModule}}
                        }
                        catch (global::Microsoft.JSInterop.JSDisconnectedException)
                        {
                        }
                    }
                    """));

        // Assert
        diagnostics.Any(static diagnostic => diagnostic.Id is "NTBA0004" or "NTBA0005").Should().Be(expectsDiagnostic);
    }

    [Theory]
    [InlineData("_error = \"Loading failed. Try again.\";", false)]
    [InlineData("Toasts.ShowError();", false)]
    [InlineData("_items = new();", true)]
    [InlineData("", true)]
    public async Task GeneralCatch_IsSilentOnlyWhenNothingReachesTheUser(string catchBody, bool expectsNtba0008)
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Loader",
                renderTreeStatements: TestComponentSources.EmptyRenderTree,
                razorMethods: $$"""
                    private string? _error;
                    private global::System.Collections.Generic.List<int> _items = new();
                    private AppToastService Toasts { get; } = new();

                    private void Load()
                    {
                        try
                        {
                            _items.Add(1);
                        }
                        catch (global::System.Exception)
                        {
                            {{catchBody}}
                        }
                    }

                    private sealed class AppToastService
                    {
                        public void ShowError()
                        {
                        }
                    }
                    """));

        // Assert
        diagnostics.Any(static diagnostic => diagnostic.Id == "NTBA0008").Should().Be(expectsNtba0008);
    }

    [Theory]
    [InlineData("catch (global::System.OperationCanceledException) { } catch (global::System.Exception ex) { global::System.Console.Error.WriteLine(ex); }", false, false)]
    [InlineData("catch (global::System.OperationCanceledException) { }", true, false)]
    [InlineData("catch (global::System.OperationCanceledException) { } catch (global::System.Exception) { }", false, true)]
    [InlineData("catch { }", false, true)]
    [InlineData("catch { throw; }", true, false)]
    [InlineData("catch (global::System.Exception ex) { global::System.Console.Error.WriteLine(ex); global::System.Action fail = () => { throw new global::System.InvalidOperationException(); }; }", false, false)]
    [InlineData("catch (global::System.Exception ex) { global::System.Console.Error.WriteLine(ex); void Fail() { throw new global::System.InvalidOperationException(); } }", false, false)]
    [InlineData("catch (global::System.Exception ex) { global::System.Console.Error.WriteLine(ex); if (_error is null) { throw; } }", true, false)]
    [InlineData("catch (global::System.Exception ex) { global::System.Console.Error.WriteLine(ex); throw new global::System.InvalidOperationException(); }", true, false)]
    [InlineData("catch (global::System.Net.Http.HttpRequestException) { }", false, false)]
    public async Task LifecycleCatchChains_DecideContainmentAndObservabilityIndependently(string catches, bool expectsNtba0003, bool expectsNtba0008)
    {
        // Act
        var ids = await AnalyzerTestHarness.GetRuleIdsAsync($$"""
            private string? _error;

            protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
            {
                try
                {
                    await {{HttpCall}};
                }
                {{catches}}
            }
            """);

        // Assert
        ids.Contains("NTBA0003").Should().Be(expectsNtba0003);
        ids.Contains("NTBA0008").Should().Be(expectsNtba0008);
    }

    [Theory]
    [InlineData("_error = $\"Load failed at {global::System.DateTime.Now}\";", false)]
    [InlineData("_error = ex.Message;", false)]
    [InlineData("_error = null;", true)]
    [InlineData("_error = \"\";", true)]
    [InlineData("_error = string.Empty;", true)]
    [InlineData("var message = ex.Message;", true)]
    [InlineData("global::System.Action show = () => _error = \"Failed\";", true)]
    public async Task GeneralCatch_SurfacesFailureOnlyThroughAMessageStoredInState(string catchBody, bool expectsNtba0008)
    {
        // Act
        var ids = await AnalyzerTestHarness.GetRuleIdsAsync($$"""
            private string? _error;
            private global::System.Collections.Generic.List<int> _items = new();

            private void Load()
            {
                try
                {
                    _items.Add(1);
                }
                catch (global::System.Exception ex)
                {
                    {{catchBody}}
                }
            }
            """);

        // Assert
        ids.Contains("NTBA0008").Should().Be(expectsNtba0008);
    }

    [Theory]
    [InlineData("catch (global::Microsoft.JSInterop.JSDisconnectedException) { }", true, false)]
    [InlineData("catch (global::Microsoft.JSInterop.JSDisconnectedException) { } catch (global::System.Exception) { }", false, true)]
    [InlineData("catch (global::Microsoft.JSInterop.JSDisconnectedException) { } catch (global::System.Exception ex) { global::System.Console.Error.WriteLine(ex); }", false, false)]
    [InlineData("catch (global::Microsoft.JSInterop.JSDisconnectedException) { } catch (global::System.Exception ex) { global::System.Console.Error.WriteLine(ex); throw; }", true, false)]
    public async Task JsDisconnectCatchOutsideDisposal_DoesNotContainTheFailure(string catches, bool expectsNtba0005, bool expectsNtba0008)
    {
        // Act
        var ids = await AnalyzerTestHarness.GetRuleIdsAsync($$"""
            [global::Microsoft.AspNetCore.Components.Inject] private global::Microsoft.JSInterop.IJSRuntime JS { get; set; } = default!;

            private async global::System.Threading.Tasks.Task HandleClick()
            {
                try
                {
                    await JS.InvokeVoidAsync("app.x");
                }
                {{catches}}
            }
            """);

        // Assert
        ids.Contains("NTBA0005").Should().Be(expectsNtba0005);
        ids.Contains("NTBA0008").Should().Be(expectsNtba0008);
    }

    [Theory]
    [InlineData("DisposeDirect", false)]
    [InlineData("DisposeCoreHelper", false)]
    [InlineData("DisposeAsyncCoreHelper", false)]
    [InlineData("OtherHelper", true)]
    [InlineData("NonJsWorkInTry", true)]
    public async Task JsCleanupSwallowingOnlyDisconnects_IsAllowedInDisposalHelpersOnly(string shape, bool expectsDiagnostic)
    {
        // Arrange
        const string catchDisconnect = "catch (global::Microsoft.JSInterop.JSDisconnectedException) { }";
        var (disposeBody, helper) = shape switch
        {
            "DisposeDirect" => ($"try {{ await JS.InvokeVoidAsync(\"app.x\"); }} {catchDisconnect}", string.Empty),
            "DisposeCoreHelper" => ("await DisposeCore();", $"private async global::System.Threading.Tasks.ValueTask DisposeCore() {{ try {{ await JS.InvokeVoidAsync(\"app.x\"); }} {catchDisconnect} }}"),
            "DisposeAsyncCoreHelper" => ("await DisposeAsyncCore();", $"private async global::System.Threading.Tasks.ValueTask DisposeAsyncCore() {{ try {{ await JS.InvokeVoidAsync(\"app.x\"); }} {catchDisconnect} }}"),
            "OtherHelper" => ("await TearDownAsync();", $"private async global::System.Threading.Tasks.ValueTask TearDownAsync() {{ try {{ await JS.InvokeVoidAsync(\"app.x\"); }} {catchDisconnect} }}"),
            _ => ($"try {{ await {HttpCall}; }} {catchDisconnect}", string.Empty)
        };

        // Act
        var ids = await AnalyzerTestHarness.GetRuleIdsAsync($$"""
            [global::Microsoft.AspNetCore.Components.Inject] private global::Microsoft.JSInterop.IJSRuntime JS { get; set; } = default!;

            public async global::System.Threading.Tasks.ValueTask DisposeAsync()
            {
                {{disposeBody}}
            }

            {{helper}}
            """);

        // Assert
        ids.Overlaps(["NTBA0004", "NTBA0005"]).Should().Be(expectsDiagnostic);
    }
}
