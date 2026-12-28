using NT.BlazorAnalyzer.Support;

namespace NT.BlazorAnalyzer.BlazorErrorHandlingAnalyzerTests;

public sealed class Ntba0002Tests
{
    [Fact]
    public async Task TryFinallyWithoutCatch_ReportsNtba0002_WhenTheRootDoesFailureProneWork()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "TryFinallyComponent",
                renderTreeStatements: TestComponentSources.CreateButtonRenderTree("HandleClick"),
                razorMethods: """
                    private void HandleClick()
                    {
                        try
                        {
                            throw new global::System.InvalidOperationException();
                        }
                        finally
                        {
                            currentCount--;
                        }
                    }
                    """));

        // Assert
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0002" && diagnostic.GetMessage().Contains("HandleClick", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RecursiveDelegation_WithoutFailureProneWork_DoesNotReportNtba0002()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "RecursiveDelegationComponent",
                renderTreeStatements: TestComponentSources.CreateButtonRenderTree("HandleClick"),
                razorMethods: """
                    private void HandleClick() => HandleClickCore();

                    private void HandleClickCore() => HandleClick();
                    """));

        // Assert
        diagnostics.Should().SatisfyRespectively(
            diagnostic => diagnostic.Id.Should().Be("NTBA0001"));
    }

    [Fact]
    public async Task InteractiveComponent_WithProtectedRiskyRootAndUncoveredTrivialRoot_DoesNotReportNtba0002()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "MixedRoots",
                renderTreeStatements: """
                    __builder.OpenElement(0, "button");
                    __builder.AddAttribute(1, "onclick", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create<global::Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this, HandleTrivial));
                    __builder.CloseElement();
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(2);
                    __builder.AddAttribute(3, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenElement(4, "button");
                        __builder2.AddAttribute(5, "onclick", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create<global::Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this, HandleRisky));
                        __builder2.CloseElement();
                    }));
                    __builder.AddAttribute(6, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
                    {
                        __builder3.OpenElement(7, "p");
                        __builder3.CloseElement();
                    }));
                    __builder.CloseComponent();
                    """,
                razorMethods: """
                    private void HandleTrivial()
                    {
                        currentCount++;
                    }

                    private void HandleRisky()
                    {
                        throw new global::System.InvalidOperationException();
                    }
                    """));

        // Assert
        diagnostics.Should().SatisfyRespectively(
            diagnostic => diagnostic.Id.Should().Be("NTBA0001"));
    }
}
