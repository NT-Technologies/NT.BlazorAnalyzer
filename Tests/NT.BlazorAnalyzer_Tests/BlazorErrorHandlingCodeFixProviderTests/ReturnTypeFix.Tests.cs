using NT.BlazorAnalyzer.Support;

namespace NT.BlazorAnalyzer.BlazorErrorHandlingCodeFixProviderTests;

public sealed class ReturnTypeFixTests
{
    [Fact]
    public async Task AsyncVoidDiagnostic_OffersTaskReturnTypeFix()
    {
        // Arrange
        const string source = """
            namespace TestComponents;

            public partial class Counter
            {
                private async void HandleClick()
                {
                    await global::System.Threading.Tasks.Task.CompletedTask;
                }
            }
            """;

        var spanStart = source.IndexOf("async void HandleClick", StringComparison.Ordinal);
        var diagnostic = CodeFixTestHarness.CreateDiagnostic("NTBA0007", "Components/Counter.razor.cs", spanStart, "async void HandleClick".Length);

        // Act
        var updatedSource = await CodeFixTestHarness.ApplyCodeActionAsync(
            path: "Components/Counter.razor.cs",
            text: source,
            diagnostic,
            new BlazorErrorHandlingCodeFixProvider(),
            title: "Change return type to Task");

        // Assert
        updatedSource.Should().Contain("private async global::System.Threading.Tasks.Task HandleClick()");
        updatedSource.Should().NotContain("async void HandleClick");
    }

    [Fact]
    public async Task AsyncVoidDiagnostic_DoesNotOfferFix_ForNonAsyncVoidMethod()
    {
        // Arrange
        const string source = """
            namespace TestComponents;

            public partial class Counter
            {
                private async global::System.Threading.Tasks.Task HandleClick()
                {
                    await global::System.Threading.Tasks.Task.CompletedTask;
                }
            }
            """;

        var spanStart = source.IndexOf("HandleClick", StringComparison.Ordinal);
        var diagnostic = CodeFixTestHarness.CreateDiagnostic("NTBA0007", "Components/Counter.razor.cs", spanStart, "HandleClick".Length);

        // Act
        var actions = await CodeFixTestHarness.GetCodeActionsAsync(
            path: "Components/Counter.razor.cs",
            text: source,
            diagnostic,
            new BlazorErrorHandlingCodeFixProvider());

        // Assert
        actions.Should().BeEmpty();
    }

    [Theory]
    // The method has to return void, so returning Task would not compile.
    [InlineData("private readonly global::System.Timers.Timer timer = new(); private void Hook() => timer.Elapsed += Run; private async void Run(object? sender, global::System.Timers.ElapsedEventArgs args)")]
    [InlineData("private object Hook() => new global::System.Threading.Timer(Run); private async void Run(object? state)")]
    [InlineData("private global::System.Action Hook() => Run; private async void Run()")]
    [InlineData("private object Hook() => (global::System.Action)this.Run; private async void Run()")]
    [InlineData("private void Hook() => Register(Run); private void Register(global::System.Action callback) { } private async void Run()")]
    [InlineData("protected override async void OnInitialized()")]
    [InlineData("public async void Dispose()")]
    [InlineData("async void global::System.IDisposable.Dispose()")]
    public async Task AsyncVoidMethodThatMustReturnVoid_IsNotOfferedTheFix(string members)
    {
        // Arrange
        var source = CreateCounter(members);
        (await CodeFixTestHarness.GetCompilationErrorsAsync(CodeFixTestHarness.ComponentPath, source)).Should().BeEmpty();

        // Act
        var actions = await CodeFixTestHarness.GetCodeActionsAsync(CodeFixTestHarness.ComponentPath, source, DiagnosticOnAsyncMethod(source), new BlazorErrorHandlingCodeFixProvider());

        // Assert
        actions.Should().BeEmpty();
    }

    [Theory]
    // These uses also accept a method that returns Task.
    [InlineData("private object Hook() => global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create<global::Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this, Run); private async void Run()")]
    [InlineData("private object Hook() => global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create<global::Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this, Run); private async void Run(global::Microsoft.AspNetCore.Components.Web.MouseEventArgs args)")]
    [InlineData("private object Hook() => InvokeAsync(Run); private async void Run()")]
    [InlineData("private void Hook() => Run(); private async void Run()")]
    [InlineData("private string Hook() => nameof(Run); private async void Run()")]
    [InlineData("private global::System.Action Hook() => () => Run(); private async void Run()")]
    public async Task AsyncVoidMethodThatCanReturnTask_CompilesAfterTheFix(string members)
    {
        // Arrange
        var source = CreateCounter(members);
        (await CodeFixTestHarness.GetCompilationErrorsAsync(CodeFixTestHarness.ComponentPath, source)).Should().BeEmpty();

        // Act
        var errors = await CodeFixTestHarness.GetCompilationErrorsAfterFixAsync(CodeFixTestHarness.ComponentPath, source, DiagnosticOnAsyncMethod(source), new BlazorErrorHandlingCodeFixProvider(), "Change return type to Task");

        // Assert
        errors.Should().BeEmpty();
    }

    private static string CreateCounter(string members) =>
        $$"""
        namespace TestComponents;

        public class Counter : global::Microsoft.AspNetCore.Components.ComponentBase{{(members.Contains("Dispose", StringComparison.Ordinal) ? ", global::System.IDisposable" : string.Empty)}}
        {
            {{members}} { await global::System.Threading.Tasks.Task.Yield(); }
        }
        """;

    private static Microsoft.CodeAnalysis.Diagnostic DiagnosticOnAsyncMethod(string source) =>
        CodeFixTestHarness.DiagnosticAt(source, "NTBA0007", "async void");
}
