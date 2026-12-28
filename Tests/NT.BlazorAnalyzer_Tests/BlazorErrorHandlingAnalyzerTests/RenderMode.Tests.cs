using Microsoft.CodeAnalysis;
using NT.BlazorAnalyzer.Support;

namespace NT.BlazorAnalyzer.BlazorErrorHandlingAnalyzerTests;

public sealed class RenderModeTests
{
    private static readonly IReadOnlyDictionary<string, string> NoOwner = new Dictionary<string, string> { ["ntba.assume_owner_error_boundary"] = "false" };

    [Fact]
    public async Task StaticSsrComponent_WithCascadingHttpContext_DoesNotReportLifecycleDiagnostic()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateStaticComponent(
                componentName: "Login",
                renderTreeStatements: TestComponentSources.EmptyRenderTree,
                razorMethods: """
                    [global::Microsoft.AspNetCore.Components.CascadingParameter]
                    private global::Microsoft.AspNetCore.Http.HttpContext HttpContext { get; set; } = default!;

                    private DataService Service { get; } = new();

                    protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
                    {
                        await Service.LoadAsync();
                    }

                    private sealed class DataService
                    {
                        public global::System.Threading.Tasks.Task LoadAsync() => new global::System.Net.Http.HttpClient().GetStringAsync("https://example.test/data");
                    }
                    """),
            new SourceFile("Http/HttpContext.cs", "namespace Microsoft.AspNetCore.Http { public abstract class HttpContext { } }"));

        // Assert
        diagnostics.Should().NotContain(static diagnostic => diagnostic.Id == "NTBA0003");
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task RoutablePageWithoutRenderMode_IsStaticUnlessRoutesAreGloballyInteractive(bool globallyInteractive, bool expectsNtba0003)
    {
        // Arrange
        var appStatements = globallyInteractive
            ? """
                __builder.OpenComponent<global::TestComponents.Routes>(0);
                __builder.AddComponentRenderMode(global::Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveServer);
                __builder.CloseComponent();
                """
            : """
                __builder.OpenComponent<global::TestComponents.Routes>(0);
                __builder.CloseComponent();
                """;

        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            [
                TestComponentSources.CreateStaticComponent(
                    componentName: "Error",
                    renderTreeStatements: TestComponentSources.EmptyRenderTree,
                    razorMethods: """
                        private global::System.Net.Http.HttpClient Http { get; } = new();

                        protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
                        {
                            await Http.GetStringAsync("https://example.test/error");
                        }
                        """),
                new SourceFile("Components/ErrorRoute.cs", """
                    namespace TestComponents;

                    [global::Microsoft.AspNetCore.Components.Route("/Error")]
                    public partial class Error
                    {
                    }
                    """),
                TestComponentSources.CreateStaticComponent(componentName: "Routes", renderTreeStatements: TestComponentSources.EmptyRenderTree),
                TestComponentSources.CreateStaticComponent(componentName: "App", renderTreeStatements: appStatements)
            ]);

        // Assert
        diagnostics.Any(static diagnostic => diagnostic.Id == "NTBA0003").Should().Be(expectsNtba0003);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task StandaloneWebAssemblyComponents_AreInteractiveWithoutRenderMode(bool standalone, bool expectsNtba0005)
    {
        // Arrange
        var program = standalone
            ? "public static class Program { public static void Main(global::Microsoft.AspNetCore.Components.WebAssembly.Hosting.WebAssemblyHostBuilder builder) => builder.RootComponents.Add(); }"
            : "public static class Program { }";

        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            [
                TestComponentSources.CreateStaticComponent(
                    componentName: "Editor",
                    renderTreeStatements: TestComponentSources.EmptyRenderTree,
                    razorMethods: """
                        [global::Microsoft.AspNetCore.Components.Inject] private global::Microsoft.JSInterop.IJSRuntime JS { get; set; } = default!;

                        private async global::System.Threading.Tasks.Task SaveAsync() => await JS.InvokeVoidAsync("app.saveDraft");
                        """),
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
                            public void Add()
                            {
                            }
                        }
                    }
                    """)
            ]);

        // Assert
        diagnostics.Any(static diagnostic => diagnostic.Id == "NTBA0005").Should().Be(expectsNtba0005);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task RoutablePageWithoutRenderMode_ReportsLifecycleAndDisposeOnlyWhenRoutesAreGloballyInteractive(bool globallyInteractive, bool expectsDiagnostics)
    {
        // Act
        var ids = await AnalyzerTestHarness.GetRuleIdsAsync([LifecycleAndDisposeWork("Dashboard"), Page("Dashboard"), .. RoutesApp(globallyInteractive)]);

        // Assert
        ids.Contains("NTBA0003").Should().Be(expectsDiagnostics);
        ids.Contains("NTBA0004").Should().Be(expectsDiagnostics);
    }

    [Theory]
    [InlineData("[global::Microsoft.AspNetCore.Components.CascadingParameter] public global::Microsoft.AspNetCore.Http.HttpContext? Ctx { get; set; }", false, false)]
    [InlineData("public global::Microsoft.AspNetCore.Http.HttpContext? Ctx { get; set; }", false, true)]
    [InlineData("", false, true)]
    [InlineData("[global::Microsoft.AspNetCore.Components.CascadingParameter] public global::Microsoft.AspNetCore.Http.HttpContext? Ctx { get; set; }", true, true)]
    public async Task CascadingHttpContext_MarksOnlyComponentsWithoutRenderModeAsStaticSsr(string httpContextProperty, bool interactive, bool expectsNtba0003)
    {
        // Arrange
        var members = $$"""
            {{httpContextProperty}}

            protected override async global::System.Threading.Tasks.Task OnInitializedAsync() => await new global::System.Net.Http.HttpClient().GetStringAsync("https://example.test");
            """;
        var component = interactive
            ? TestComponentSources.CreateInteractiveComponent("Widget", TestComponentSources.EmptyRenderTree, members)
            : TestComponentSources.CreateStaticComponent("Widget", TestComponentSources.EmptyRenderTree, members);

        // Act
        var ids = await AnalyzerTestHarness.GetRuleIdsAsync([component], null, NoOwner);

        // Assert
        ids.Contains("NTBA0003").Should().Be(expectsNtba0003);
    }

    [Theory]
    [InlineData("global::Microsoft.AspNetCore.Components.Routing.Router", true, true)]
    [InlineData("global::Microsoft.AspNetCore.Components.Routing.Router", false, false)]
    [InlineData("global::TestComponents.Shell", true, false)]
    public async Task RouterOpenedWithRenderMode_MakesRoutablePagesInteractive(string openedType, bool withRenderMode, bool expectsNtba0003)
    {
        // Act
        var ids = await AnalyzerTestHarness.GetRuleIdsAsync([
            LifecycleAndDisposeWork("Dashboard"),
            Page("Dashboard"),
            .. RoutesApp(withRenderMode, routesTypeName: "Shell", openedType: openedType)]);

        // Assert
        ids.Contains("NTBA0003").Should().Be(expectsNtba0003);
    }

    private static IEnumerable<SourceFile> RoutesApp(bool globallyInteractive, string routesTypeName = "Routes", string openedType = "global::TestComponents.Routes") =>
    [
        TestComponentSources.CreateStaticComponent(routesTypeName, TestComponentSources.EmptyRenderTree),
        TestComponentSources.CreateStaticComponent("App", $$"""
            __builder.OpenComponent<{{openedType}}>(0);
            {{(globallyInteractive ? "__builder.AddComponentRenderMode(global::Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveServer);" : string.Empty)}}
            __builder.CloseComponent();
            """)
    ];

    private static SourceFile Page(string name) => new($"Components/{name}Route.cs", $$"""
        namespace TestComponents;

        [global::Microsoft.AspNetCore.Components.Route("/{{name}}")]
        public partial class {{name}} : global::System.IDisposable
        {
        }
        """);

    private static SourceFile LifecycleAndDisposeWork(string name) => TestComponentSources.CreateStaticComponent(
        name,
        TestComponentSources.EmptyRenderTree,
        $$"""
        private global::System.Net.Http.HttpClient Http { get; } = new();

        protected override async global::System.Threading.Tasks.Task OnInitializedAsync() => await Http.GetStringAsync("https://example.test");

        public void Dispose() { _ = Http.GetStringAsync("https://example.test"); }
        """);
}
