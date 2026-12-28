using NT.BlazorAnalyzer.Support;

namespace NT.BlazorAnalyzer.BlazorErrorHandlingAnalyzerTests;

public sealed class Ntba0007Tests
{
    private const string Unhandled = "await new global::System.Net.Http.HttpClient().GetStringAsync(\"https://example.test\");";

    private const string Handled = "try { " + Unhandled + " } catch (global::System.Exception exception) { await DispatchExceptionAsync(exception); }";

    [Fact]
    public async Task AsyncVoidMethod_ReportsNtba0007()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "AsyncVoidComponent",
                renderTreeStatements: """
                    __builder.OpenElement(0, "button");
                    __builder.AddAttribute(1, "onclick", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create<global::Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this, HandleClick));
                    __builder.CloseElement();
                    """,
                razorMethods: """
                    private async void HandleClick()
                    {
                        await global::System.Threading.Tasks.Task.CompletedTask;
                    }
                    """));

        // Assert
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0007");
    }

    [Theory]
    // An event handler or timer callback has to return void, so the advice cannot be followed. NTBA0012 judges its failures.
    [InlineData("private void Hook() => timer.Elapsed += OnElapsed;", Handled, "")]
    [InlineData("private void Hook() => timer.Elapsed += OnElapsed;", Unhandled, "NTBA0012")]
    [InlineData("private void Hook() => timer.Elapsed += this.OnElapsed;", Handled, "")]
    [InlineData("private void Hook() => timer.Elapsed += new global::System.Timers.ElapsedEventHandler(OnElapsed);", Handled, "")]
    // Calling the method from a lambda does not fix its return type.
    [InlineData("private void Hook() => timer.Elapsed += (sender, args) => OnElapsed(sender, args);", Handled, "NTBA0007")]
    // Neither does unsubscribing it.
    [InlineData("private void Hook() => timer.Elapsed -= OnElapsed;", Handled, "NTBA0007")]
    [InlineData("", Handled, "NTBA0007")]
    public async Task AsyncVoidHandler_IsReportedOnlyWhenItCouldReturnTask(string subscription, string body, string expectedRuleIds)
    {
        // Act
        var ruleIds = await AnalyzerTestHarness.GetRuleIdsAsync($$"""
            private readonly global::System.Timers.Timer timer = new();

            {{subscription}}

            private async void OnElapsed(object? sender, global::System.Timers.ElapsedEventArgs args) { {{body}} }
            """);

        // Assert
        string.Join(",", ruleIds).Should().Be(expectedRuleIds);
    }

    [Theory]
    [InlineData(Handled, "")]
    [InlineData(Unhandled, "NTBA0012")]
    public async Task AsyncVoidThreadingTimerCallback_IsLeftToNtba0012(string body, string expectedRuleIds)
    {
        // Act
        var ruleIds = await AnalyzerTestHarness.GetRuleIdsAsync($$"""
            private global::System.Threading.Timer? timer;

            private void Start() => timer = new global::System.Threading.Timer(OnTick, null, 0, 1000);

            private async void OnTick(object? state) { {{body}} }
            """);

        // Assert
        string.Join(",", ruleIds).Should().Be(expectedRuleIds);
    }

    [Theory]
    // NTBA0012 does not cover framework events, so an unhandled failure there is still reported here.
    [InlineData(Handled, "")]
    [InlineData(Unhandled, "NTBA0007")]
    public async Task AsyncVoidFrameworkEventHandler_IsReportedOnlyWhenAFailureIsUnhandled(string body, string expectedRuleIds)
    {
        // Act
        var ruleIds = await AnalyzerTestHarness.GetRuleIdsAsync($$"""
            private readonly global::Microsoft.AspNetCore.Components.Forms.EditContext context = new(new object());

            private void Hook() => context.OnFieldChanged += OnFieldChanged;

            private async void OnFieldChanged(object? sender, global::Microsoft.AspNetCore.Components.Forms.FieldChangedEventArgs args) { {{body}} }
            """);

        // Assert
        string.Join(",", ruleIds).Should().Be(expectedRuleIds);
    }

    [Fact]
    public async Task AsyncVoidHandler_SubscribedInAnotherPartialFile_IsNotReported()
    {
        // Arrange
        var component = TestComponentSources.CreateInteractiveComponent("Loader", TestComponentSources.EmptyRenderTree, $$"""
            private async void OnElapsed(object? sender, global::System.Timers.ElapsedEventArgs args) { {{Handled}} }
            """);
        var codeBehind = TestComponentSources.CreateCodeBehind("Loader", """
            private readonly global::System.Timers.Timer timer = new();

            private void Hook() => timer.Elapsed += OnElapsed;
            """);

        // Act
        var ruleIds = await AnalyzerTestHarness.GetRuleIdsAsync([component, codeBehind]);

        // Assert
        ruleIds.Should().BeEmpty();
    }

    [Fact]
    public async Task AsyncVoidLifecycleOverride_ReportsNtba0007()
    {
        // Act
        var ruleIds = await AnalyzerTestHarness.GetRuleIdsAsync($$"""
            protected override async void OnInitialized() { {{Handled}} }
            """);

        // Assert
        ruleIds.Should().Equal("NTBA0007");
    }
}
