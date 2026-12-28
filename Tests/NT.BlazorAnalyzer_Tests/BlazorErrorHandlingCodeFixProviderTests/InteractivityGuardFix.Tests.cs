using NT.BlazorAnalyzer.Support;

namespace NT.BlazorAnalyzer.BlazorErrorHandlingCodeFixProviderTests;

public sealed class InteractivityGuardFixTests
{
    [Fact]
    public async Task InteractivityGuardDiagnostic_OffersGuardFix()
    {
        // Arrange
        const string source = """
            namespace TestComponents;

            public partial class Counter
            {
                private global::Microsoft.JSInterop.IJSRuntime JS => default!;

                protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
                {
                    await JS.InvokeVoidAsync("doSomething");
                }
            }
            """;

        var spanStart = source.IndexOf("OnInitializedAsync", StringComparison.Ordinal);
        var diagnostic = CodeFixTestHarness.CreateDiagnostic("NTBA0006", "Components/Counter.razor.cs", spanStart, "OnInitializedAsync".Length);

        // Act
        var updatedSource = await CodeFixTestHarness.ApplyCodeActionAsync(
            path: "Components/Counter.razor.cs",
            text: source,
            diagnostic,
            new BlazorErrorHandlingCodeFixProvider(),
            title: "Guard with RendererInfo.IsInteractive");

        // Assert
        updatedSource.Should().Contain("if (RendererInfo.IsInteractive)");
        updatedSource.Should().Contain("await JS.InvokeVoidAsync(\"doSomething\");");
    }

    [Fact]
    public async Task InteractivityGuardDiagnostic_OffersGuardFix_ForExpressionBodiedMethod()
    {
        // Arrange
        const string source = """
            namespace TestComponents;

            public partial class Counter
            {
                private global::Microsoft.JSInterop.IJSRuntime JS => default!;

                protected override async global::System.Threading.Tasks.Task OnInitializedAsync() => await JS.InvokeVoidAsync("doSomething");
            }
            """;

        var spanStart = source.IndexOf("OnInitializedAsync", StringComparison.Ordinal);
        var diagnostic = CodeFixTestHarness.CreateDiagnostic("NTBA0006", "Components/Counter.razor.cs", spanStart, "OnInitializedAsync".Length);

        // Act
        var updatedSource = await CodeFixTestHarness.ApplyCodeActionAsync(
            path: "Components/Counter.razor.cs",
            text: source,
            diagnostic,
            new BlazorErrorHandlingCodeFixProvider(),
            title: "Guard with RendererInfo.IsInteractive");

        // Assert
        updatedSource.Should().Contain("if (RendererInfo.IsInteractive)");
        updatedSource.Should().Contain("await JS.InvokeVoidAsync(\"doSomething\");");
    }

    [Fact]
    public async Task InteractivityGuardDiagnostic_DoesNotOfferFix_WhenRendererInfoAlreadyReferenced()
    {
        // Arrange
        const string source = """
            namespace TestComponents;

            public partial class Counter
            {
                private RenderInfo RendererInfo { get; } = new RenderInfo();
                private global::Microsoft.JSInterop.IJSRuntime JS => default!;

                protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
                {
                    if (RendererInfo.IsInteractive)
                    {
                        await JS.InvokeVoidAsync("doSomething");
                    }
                }

                private sealed class RenderInfo
                {
                    public bool IsInteractive { get; } = true;
                }
            }
            """;

        var spanStart = source.IndexOf("OnInitializedAsync", StringComparison.Ordinal);
        var diagnostic = CodeFixTestHarness.CreateDiagnostic("NTBA0006", "Components/Counter.razor.cs", spanStart, "OnInitializedAsync".Length);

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
    public async Task InteractivityGuardDiagnostic_DoesNotOfferFix_ForNonAsyncTaskMethod()
    {
        // Arrange
        const string source = """
            namespace TestComponents;

            public partial class Counter
            {
                protected override global::System.Threading.Tasks.Task OnInitializedAsync() => global::System.Threading.Tasks.Task.CompletedTask;
            }
            """;

        var spanStart = source.IndexOf("OnInitializedAsync", StringComparison.Ordinal);
        var diagnostic = CodeFixTestHarness.CreateDiagnostic("NTBA0006", "Components/Counter.razor.cs", spanStart, "OnInitializedAsync".Length);

        // Act
        var actions = await CodeFixTestHarness.GetCodeActionsAsync(
            path: "Components/Counter.razor.cs",
            text: source,
            diagnostic,
            new BlazorErrorHandlingCodeFixProvider());

        // Assert
        actions.Should().BeEmpty();
    }
}
