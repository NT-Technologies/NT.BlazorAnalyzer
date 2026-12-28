using Microsoft.CodeAnalysis;
using NT.BlazorAnalyzer.Support;

namespace NT.BlazorAnalyzer.DiagnosticDescriptorsTests;

public sealed class DefaultSeverityTests
{
    private const string BackgroundMembers = """
        private DataService Service { get; } = new();

        public sealed class DataService
        {
            public global::System.Threading.Tasks.Task LoadAsync() => new global::System.Net.Http.HttpClient().GetStringAsync("https://example.test/data");

            public void Load() => new global::System.Net.Http.HttpClient().GetStringAsync("https://example.test/data").Wait();

            public event global::System.EventHandler? Changed;
        }
        """;

    [Theory]
    [InlineData("NTBA0001", DiagnosticSeverity.Info)]
    [InlineData("NTBA0002", DiagnosticSeverity.Info)]
    [InlineData("NTBA0003", DiagnosticSeverity.Warning)]
    [InlineData("NTBA0004", DiagnosticSeverity.Warning)]
    [InlineData("NTBA0005", DiagnosticSeverity.Warning)]
    [InlineData("NTBA0006", DiagnosticSeverity.Warning)]
    [InlineData("NTBA0007", DiagnosticSeverity.Warning)]
    [InlineData("NTBA0008", DiagnosticSeverity.Warning)]
    [InlineData("NTBA0009", DiagnosticSeverity.Info)]
    [InlineData("NTBA0010", DiagnosticSeverity.Warning)]
    [InlineData("NTBA0011", DiagnosticSeverity.Warning)]
    [InlineData("NTBA0012", DiagnosticSeverity.Warning)]
    public async Task Rule_HasDocumentedDefaultSeverity(string ruleId, DiagnosticSeverity expectedSeverity)
    {
        // Arrange
        var (sources, additionalFiles) = CreateTrigger(ruleId);

        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(sources, additionalFiles);

        // Assert
        // Reporting at all proves the trigger is live, so the severity assertion cannot pass vacuously.
        var reported = diagnostics.Where(diagnostic => diagnostic.Id == ruleId).ToArray();
        reported.Should().NotBeEmpty();
        reported.Should().AllSatisfy(diagnostic => diagnostic.Severity.Should().Be(expectedSeverity));
    }

    private static (SourceFile[] Sources, AdditionalSourceFile[]? AdditionalFiles) CreateTrigger(string ruleId)
    {
        SourceFile[] Interactive(string renderTree, string? methods) =>
            [TestComponentSources.CreateInteractiveComponent("Probe", renderTree, methods)];

        return ruleId switch
        {
            "NTBA0001" or "NTBA0002" => (Interactive(TestComponentSources.ButtonRenderTree, "private void HandleClick() => throw new global::System.InvalidOperationException();"), null),
            "NTBA0003" => (Interactive(TestComponentSources.EmptyRenderTree, """
                protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
                {
                    await new global::System.Net.Http.HttpClient().GetStringAsync("https://example.test");
                }
                """), null),
            "NTBA0004" => (Interactive(TestComponentSources.EmptyRenderTree, """
                public void Dispose()
                {
                    new global::System.Net.Http.HttpClient().GetStringAsync("https://example.test").Wait();
                }
                """), null),
            "NTBA0005" => (Interactive(TestComponentSources.ButtonRenderTree, """
                private global::Microsoft.JSInterop.IJSRuntime JS => default!;

                private async global::System.Threading.Tasks.Task HandleClick()
                {
                    await JS.InvokeVoidAsync("doSomething");
                }
                """), null),
            "NTBA0006" => (Interactive(TestComponentSources.EmptyRenderTree, """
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
                """), null),
            "NTBA0007" => (Interactive(TestComponentSources.ButtonRenderTree, """
                private async void HandleClick()
                {
                    await global::System.Threading.Tasks.Task.CompletedTask;
                }
                """), null),
            "NTBA0008" => (Interactive(TestComponentSources.ButtonRenderTree, """
                private void HandleClick()
                {
                    try
                    {
                        throw new global::System.InvalidOperationException();
                    }
                    catch (global::System.Exception)
                    {
                    }
                }
                """), null),
            "NTBA0009" => (Interactive("""
                __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                {
                    __builder2.OpenElement(2, "div");
                    __builder2.CloseElement();
                }));
                __builder.CloseComponent();
                """, null), null),
            "NTBA0010" => (
                [
                    TestComponentSources.CreateStaticComponent(
                        componentName: "MainLayout",
                        renderTreeStatements: """
                            __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                            __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                            {
                                __builder2.AddContent(2, Body);
                            }));
                            __builder.AddAttribute(3, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
                            {
                                __builder3.OpenElement(4, "p");
                                __builder3.CloseElement();
                            }));
                            __builder.CloseComponent();
                            """,
                        baseType: "global::Microsoft.AspNetCore.Components.LayoutComponentBase")
                ],
                [
                    TestComponentSources.CreateRazorMarkup(
                        componentName: "MainLayout",
                        markup: """
                            @inherits LayoutComponentBase
                            <ErrorBoundary>
                                @Body
                                <ErrorContent>
                                    <p>Error</p>
                                </ErrorContent>
                            </ErrorBoundary>
                            """)
                ]),
            "NTBA0011" => (Interactive(TestComponentSources.EmptyRenderTree, BackgroundMembers + """

                private void Start() { _ = Service.LoadAsync(); }
                """), null),
            "NTBA0012" => (Interactive(TestComponentSources.EmptyRenderTree, BackgroundMembers + """

                private void Start() => Service.Changed += (_, _) => Service.Load();
                """), null),
            _ => throw new ArgumentOutOfRangeException(nameof(ruleId), ruleId, null)
        };
    }
}
