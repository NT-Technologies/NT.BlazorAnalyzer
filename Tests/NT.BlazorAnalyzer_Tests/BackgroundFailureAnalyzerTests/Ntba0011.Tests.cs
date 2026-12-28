using NT.BlazorAnalyzer.Support;

namespace NT.BlazorAnalyzer.BackgroundFailureAnalyzerTests;

public sealed class Ntba0011Tests
{
    [Theory]
    [InlineData("private void Start() { _ = Service.LoadAsync(); }", true)]
    [InlineData("private void Start() { Service.LoadAsync(); }", true)]
    [InlineData("private void Start() { _ = UnsafeAsync(); }", true)]
    [InlineData("private void Start() { _ = global::System.Threading.Tasks.Task.Run(async () => await Service.LoadAsync()); }", true)]
    [InlineData("private void Start() { _ = Service.LoadAsync().ConfigureAwait(false); }", true)]
    [InlineData("private async global::System.Threading.Tasks.Task Start() { Service.LoadAsync(); await global::System.Threading.Tasks.Task.CompletedTask; }", false)]
    [InlineData("private void Start() { _ = SafeAsync(); }", false)]
    [InlineData("private void Start() { _ = InvokeAsync(StateHasChanged); }", false)]
    [InlineData("private void Start() { _ = global::System.Threading.Tasks.Task.Delay(10); }", false)]
    [InlineData("private async global::System.Threading.Tasks.Task Start() => await Service.LoadAsync();", false)]
    public async Task UnobservedTask_IsReportedOnlyWhenItsFailureIsLost(string method, bool expectsDiagnostic)
    {
        // Act
        var diagnostics = await Worker.GetDiagnosticsAsync(method);

        // Assert
        diagnostics.Any(static diagnostic => diagnostic.Id == "NTBA0011").Should().Be(expectsDiagnostic);
    }

    [Theory]
    // A non-async lambda is its own function: CS4014 does not cover it, so it is reported even inside an async method.
    [InlineData("private async global::System.Threading.Tasks.Task Start() { global::System.Action run = () => { Service.LoadAsync(); }; run(); await global::System.Threading.Tasks.Task.CompletedTask; }", true)]
    [InlineData("private void Start() { global::System.Action run = () => { Service.LoadAsync(); }; run(); }", true)]
    // Async lambda and async local function: the compiler already warns (CS4014), so the analyzer stays quiet.
    [InlineData("private void Start() { global::System.Func<global::System.Threading.Tasks.Task> run = async () => { Service.LoadAsync(); await global::System.Threading.Tasks.Task.CompletedTask; }; _ = run; }", false)]
    [InlineData("private void Start() { async global::System.Threading.Tasks.Task Local() { Service.LoadAsync(); await global::System.Threading.Tasks.Task.CompletedTask; } _ = Local; }", false)]
    public async Task BareTaskStatement_IsJudgedByTheNearestEnclosingFunction(string method, bool expectsDiagnostic)
    {
        // Act
        var diagnostics = await Worker.GetDiagnosticsAsync(method);

        // Assert
        diagnostics.Any(static diagnostic => diagnostic.Id == "NTBA0011").Should().Be(expectsDiagnostic);
    }

    [Fact]
    public async Task TaskRunInsideCatchingTry_IsStillReported_BecauseCatchCannotObserveTheTask()
    {
        // Act
        var diagnostics = await Worker.GetDiagnosticsAsync(
            "private void Report(global::System.Exception exception) { } " +
            "private void Start() { try { _ = global::System.Threading.Tasks.Task.Run(async () => await Service.LoadAsync()); } catch (global::System.Exception exception) { Report(exception); } }");

        // Assert
        diagnostics.Should().ContainSingle(static diagnostic => diagnostic.Id == "NTBA0011");
    }

    [Theory]
    [InlineData("private void Start() { var pending = Service.LoadAsync(); }", false)]
    [InlineData("private void Start() { _ = Service.LoadAsync(); }", true)]
    public async Task NamedTaskAssignment_IsNotAnUnobservedDiscard(string method, bool expectsDiagnostic)
    {
        // Act
        var diagnostics = await Worker.GetDiagnosticsAsync(method);

        // Assert
        diagnostics.Any(static diagnostic => diagnostic.Id == "NTBA0011").Should().Be(expectsDiagnostic);
    }

    [Fact]
    public async Task NonComponentClass_IsNotReported_WhileComponentWithSameCallIs()
    {
        // Arrange
        var plain = new SourceFile("Plain.cs", """
            namespace TestComponents;

            public sealed class Plain
            {
                public void Start() { _ = new Worker.DataService().LoadAsync(); }
            }
            """);

        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(Worker.Create("private void Start() { _ = Service.LoadAsync(); }"), plain);

        // Assert
        var reported = diagnostics.Should().ContainSingle(static diagnostic => diagnostic.Id == "NTBA0011").Subject;
        reported.Location.SourceTree!.FilePath.Should().NotBe("Plain.cs");
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task ComponentWithoutRenderMode_IsInteractiveOnlyInStandaloneWebAssembly(bool standalone, bool expectsDiagnostic)
    {
        // Arrange
        var program = standalone
            ? "public static class Program { public static void Main(global::Microsoft.AspNetCore.Components.WebAssembly.Hosting.WebAssemblyHostBuilder builder) => builder.RootComponents.Add(); }"
            : "public static class Program { }";
        var component = TestComponentSources.CreateStaticComponent(
            componentName: "Worker",
            renderTreeStatements: """
                __builder.OpenElement(0, "div");
                __builder.CloseElement();
                """,
            razorMethods: Worker.Members + Environment.NewLine + "private void Start() { _ = Service.LoadAsync(); }");

        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            component,
            new SourceFile("Program.cs", program),
            new SourceFile("Hosting.cs", """
                namespace Microsoft.AspNetCore.Components.WebAssembly.Hosting
                {
                    public sealed class WebAssemblyHostBuilder
                    {
                        public RootComponentList RootComponents { get; } = new();
                    }

                    public sealed class RootComponentList
                    {
                        public void Add() { }
                    }
                }
                """));

        // Assert
        diagnostics.Any(static diagnostic => diagnostic.Id == "NTBA0011").Should().Be(expectsDiagnostic);
    }

    [Theory]
    // The callee is followed and judged by what it does, whether it is in the same file or another partial file.
    [InlineData(true, true)]
    [InlineData(false, true)]
    public async Task MemberCallee_IsFollowedInAnyPartialFileOfTheComponent(bool calleeInSameFile, bool expectsDiagnostic)
    {
        // Arrange
        const string callee = "private async global::System.Threading.Tasks.Task LoadFromPartialAsync() => await Service.LoadAsync();";
        var component = Worker.Create("private void Start() { _ = LoadFromPartialAsync(); }" + (calleeInSameFile ? Environment.NewLine + callee : string.Empty));
        var sources = calleeInSameFile
            ? [component]
            : new[] { component, TestComponentSources.CreateCodeBehind("Worker", callee) };

        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(sources);

        // Assert
        diagnostics.Any(static diagnostic => diagnostic.Id == "NTBA0011").Should().Be(expectsDiagnostic);
    }
}
