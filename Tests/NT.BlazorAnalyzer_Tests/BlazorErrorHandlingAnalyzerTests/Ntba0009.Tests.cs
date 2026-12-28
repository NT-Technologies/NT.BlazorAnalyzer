using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using NT.BlazorAnalyzer.Support;

namespace NT.BlazorAnalyzer.BlazorErrorHandlingAnalyzerTests;

public sealed class Ntba0009Tests
{
    [Fact]
    public async Task RootErrorBoundaryWithoutErrorContent_ReportsNtba0009()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "BoundaryComponent",
                renderTreeStatements: """
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                    __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenElement(2, "div");
                        __builder2.CloseElement();
                    }));
                    __builder.CloseComponent();
                    """));

        // Assert
        var diagnostic = diagnostics.Should().ContainSingle(diagnostic => diagnostic.Id == "NTBA0009").Subject;
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Info);
    }

    [Fact]
    public async Task RootErrorBoundaryWithErrorContent_DoesNotReportNtba0009()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "BoundaryComponent",
                renderTreeStatements: """
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                    __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenElement(2, "div");
                        __builder2.CloseElement();
                    }));
                    __builder.AddAttribute(3, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
                    {
                        __builder3.OpenElement(4, "p");
                        __builder3.CloseElement();
                    }));
                    __builder.CloseComponent();
                    """));

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0009");
    }

    [Fact]
    public async Task DerivedRootErrorBoundaryWithoutBuiltInFallback_ReportsNtba0009()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateCustomBoundary("CustomBoundary"),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "BoundaryComponent",
                renderTreeStatements: """
                    __builder.OpenComponent<global::TestComponents.CustomBoundary>(0);
                    __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenElement(2, "div");
                        __builder2.CloseElement();
                    }));
                    __builder.CloseComponent();
                    """));

        // Assert
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0009");
    }

    [Fact]
    public async Task DerivedRootErrorBoundaryWithBuiltInFallback_DoesNotReportNtba0009()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateStaticComponent(
                componentName: "CustomBoundary",
                baseType: "global::Microsoft.AspNetCore.Components.Web.ErrorBoundary",
                renderTreeStatements: """
                    if (CurrentException is null)
                    {
                        __builder.AddContent(0, ChildContent);
                    }
                    else
                    {
                        __builder.OpenElement(1, "p");
                        __builder.AddContent(2, "Fallback");
                        __builder.CloseElement();
                    }
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "BoundaryComponent",
                renderTreeStatements: """
                    __builder.OpenComponent<global::TestComponents.CustomBoundary>(0);
                    __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenElement(2, "div");
                        __builder2.CloseElement();
                    }));
                    __builder.CloseComponent();
                    """));

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0009");
    }

    [Fact]
    public async Task BoundaryRootWithDirectNestedElement_IsRecognized()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "NestedBoundaryRootComponent",
                renderTreeStatements: """
                    var sequence = 0;
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(sequence++);
                    __builder.OpenElement(sequence++, "section");
                    __builder.CloseElement();
                    __builder.CloseComponent();
                    """));

        // Assert
        diagnostics.Should().SatisfyRespectively(
            diagnostic => diagnostic.Id.Should().Be("NTBA0009"));
    }

    [Fact]
    public async Task MissingErrorContent_UsesRazorMarkupLocation_WhenRazorSourceIsAvailable()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            sources:
            [
                TestComponentSources.CreateInteractiveComponent(
                    componentName: "BoundaryMarkupCounter",
                    renderTreeStatements: """
                        __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                        __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                        {
                            __builder2.OpenElement(2, "button");
                            __builder2.AddAttribute(3, "onclick", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create<global::Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this, HandleClick));
                            __builder2.CloseElement();
                        }));
                        __builder.CloseComponent();
                        """,
                    razorMethods: """
                        private void HandleClick()
                        {
                            currentCount++;
                        }
                        """)
            ],
            additionalFiles:
            [
                TestComponentSources.CreateRazorMarkup(
                    componentName: "BoundaryMarkupCounter",
                    markup: """
                        @rendermode InteractiveServer
                        <ErrorBoundary>
                            <button @onclick="HandleClick">Click</button>
                        </ErrorBoundary>
                        """)
            ]);

        // Assert
        var diagnostic = diagnostics.Should().ContainSingle(static item => item.Id == "NTBA0009").Subject;
        diagnostic.Location.GetLineSpan().Path.Should().EndWithEquivalentOf("Components/BoundaryMarkupCounter.razor");
    }

    [Theory]
    [InlineData("global::Lib.OwnUiBoundary", false)]
    [InlineData("global::Lib.PlainBoundary", true)]
    [InlineData("global::Microsoft.AspNetCore.Components.Web.ErrorBoundary", true)]
    public async Task RootBoundaryFromReferencedAssembly_ReportsMissingErrorContentOnlyWhenItUsesTheDefaultFallback(string boundaryType, bool expectsNtba0009)
    {
        // Arrange
        var library = CSharpCompilation.Create(
            "Lib",
            [CSharpSyntaxTree.ParseText("""
                namespace Lib;

                public class OwnUiBoundary : global::Microsoft.AspNetCore.Components.Web.ErrorBoundary
                {
                    protected override void BuildRenderTree(global::Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder) => builder.AddContent(0, "own fallback");
                }

                public class PlainBoundary : global::Microsoft.AspNetCore.Components.Web.ErrorBoundary
                {
                }
                """, cancellationToken: TestContext.Current.CancellationToken)],
            PlatformReferences.All,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var stream = new MemoryStream();
        var emitted = library.Emit(stream, cancellationToken: TestContext.Current.CancellationToken);
        emitted.Success.Should().BeTrue(string.Join(Environment.NewLine, emitted.Diagnostics));

        var component = TestComponentSources.CreateInteractiveComponent("RootComponent", $$"""
            __builder.OpenComponent<{{boundaryType}}>(0);
            __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
            {
                __builder2.OpenElement(2, "div");
                __builder2.CloseElement();
            }));
            __builder.CloseComponent();
            """);
        var compilation = CSharpCompilation.Create(
            "Consumer",
            [CSharpSyntaxTree.ParseText(component.Text, new CSharpParseOptions(LanguageVersion.Preview), component.Path, cancellationToken: TestContext.Current.CancellationToken)],
            [.. PlatformReferences.All, MetadataReference.CreateFromImage(stream.ToArray())],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var options = new AnalyzerOptions([], new InMemoryAnalyzerConfigOptionsProvider(new Dictionary<string, string>()));

        // Act
        var diagnostics = await compilation
            .WithAnalyzers([new BlazorErrorHandlingAnalyzer()], new CompilationWithAnalyzersOptions(options, null, true, false))
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);

        // Assert
        diagnostics.Should().NotContain(static diagnostic => diagnostic.Id == "AD0001");
        diagnostics.Any(static diagnostic => diagnostic.Id == "NTBA0009").Should().Be(expectsNtba0009);
    }
}
