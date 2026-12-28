using NT.BlazorAnalyzer.Support;

namespace NT.BlazorAnalyzer.BlazorErrorHandlingAnalyzerTests;

public sealed class Ntba0010Tests
{
    [Fact]
    public async Task StaticLayoutBoundary_ReportsNtba0010()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            sources:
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
            additionalFiles:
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
            ]);

        // Assert
        var diagnostic = diagnostics.Should().ContainSingle(static item => item.Id == "NTBA0010").Subject;
        diagnostic.GetMessage().Should().ContainEquivalentOf("static layout");
        diagnostic.Location.GetLineSpan().Path.Should().EndWithEquivalentOf("Components/MainLayout.razor");
    }

    [Fact]
    public async Task StaticLayoutBoundaryWithRouteKey_StillReportsNtba0010()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            sources:
            [
                TestComponentSources.CreateStaticComponent(
                    componentName: "MainLayout",
                    renderTreeStatements: """
                        __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                        __builder.SetKey(CurrentRoute);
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
                    razorMethods: """
                        private string CurrentRoute => "/claims";
                        """,
                    baseType: "global::Microsoft.AspNetCore.Components.LayoutComponentBase")
            ],
            additionalFiles:
            [
                TestComponentSources.CreateRazorMarkup(
                    componentName: "MainLayout",
                    markup: """
                        @inherits LayoutComponentBase
                        <ErrorBoundary @key="CurrentRoute">
                            @Body
                            <ErrorContent>
                                <p>Error</p>
                            </ErrorContent>
                        </ErrorBoundary>
                        """)
            ]);

        // Assert
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0010");
    }

    [Fact]
    public async Task StaticLayoutBoundaryWithSnapshotRouteKey_ReportsNtba0010()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            sources:
            [
                TestComponentSources.CreateStaticComponent(
                    componentName: "MainLayout",
                    renderTreeStatements: """
                        __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                        __builder.SetKey(_currentRoute);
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
                    razorMethods: """
                        private string _currentRoute = default!;
                        private global::Microsoft.AspNetCore.Components.NavigationManager _navManager = default!;

                        protected override void OnInitialized()
                        {
                            _currentRoute = _navManager.Uri;
                        }
                        """,
                    baseType: "global::Microsoft.AspNetCore.Components.LayoutComponentBase")
            ],
            additionalFiles:
            [
                TestComponentSources.CreateRazorMarkup(
                    componentName: "MainLayout",
                    markup: """
                        @inherits LayoutComponentBase
                        @inject NavigationManager _navManager

                        <ErrorBoundary @key="_currentRoute">
                            @Body
                            <ErrorContent>
                                <p>Error</p>
                            </ErrorContent>
                        </ErrorBoundary>

                        @code {
                            private string _currentRoute = default!;

                            protected override void OnInitialized()
                            {
                                _currentRoute = _navManager.Uri;
                            }
                        }
                        """)
            ]);

        // Assert
        var diagnostic = diagnostics.Should().ContainSingle(static item => item.Id == "NTBA0010").Subject;
        diagnostic.GetMessage().Should().ContainEquivalentOf("won't catch interactive event failures");
        diagnostic.Location.GetLineSpan().Path.Should().EndWithEquivalentOf("Components/MainLayout.razor");
    }

    [Fact]
    public async Task LayoutBoundary_WithGloballyInteractiveRoutes_DoesNotReportNtba0010()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            sources:
            [
                TestComponentSources.CreateStaticComponent(componentName: "Routes", renderTreeStatements: ""),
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
                    baseType: "global::Microsoft.AspNetCore.Components.LayoutComponentBase"),
                TestComponentSources.CreateStaticComponent(
                    componentName: "App",
                    renderTreeStatements: """
                        __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.HeadOutlet>(0);
                        __builder.AddComponentRenderMode(global::Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveServer);
                        __builder.CloseComponent();
                        __builder.OpenComponent<global::TestComponents.Routes>(1);
                        __builder.AddComponentRenderMode(global::Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveServer);
                        __builder.CloseComponent();
                        """)
            ],
            additionalFiles:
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
            ]);

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0010");
    }

    [Theory]
    [InlineData(@"obj\Debug\net10.0\Microsoft.CodeAnalysis.Razor.Compiler\Microsoft.NET.Sdk.Razor.SourceGenerators.RazorSourceGenerator\Layout\MainLayout_razor.g.cs")]
    [InlineData("obj/Debug/net10.0/Microsoft.CodeAnalysis.Razor.Compiler/Microsoft.NET.Sdk.Razor.SourceGenerators.RazorSourceGenerator/Layout/MainLayout_razor.g.cs")]
    public async Task LayoutBoundaryWithoutRouteKey_UsesRazorMarkupLocation_ForSourceGeneratorPath(string generatedPath)
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            sources:
            [
                new SourceFile(
                    Path: generatedPath,
                    Text: """
                        namespace TestComponents
                        {
                            public partial class MainLayout : global::Microsoft.AspNetCore.Components.LayoutComponentBase
                            {
                                protected override void BuildRenderTree(global::Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder __builder)
                                {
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
                                }
                            }
                        }
                        """)
            ],
            additionalFiles:
            [
                TestComponentSources.CreateRazorMarkup(
                    componentName: "Layout/MainLayout",
                    markup: """
                        @inherits LayoutComponentBase
                        <ErrorBoundary>
                            @Body
                            <ErrorContent>
                                <p>Error</p>
                            </ErrorContent>
                        </ErrorBoundary>
                        """)
            ]);

        // Assert
        var diagnostic = diagnostics.Should().ContainSingle().Subject;
        diagnostic.Id.Should().Be("NTBA0010");
        diagnostic.Location.GetLineSpan().Path.Should().Be("Layout/MainLayout.razor");
    }
}
