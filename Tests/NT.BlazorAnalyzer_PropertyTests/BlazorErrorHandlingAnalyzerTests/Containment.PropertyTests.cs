namespace NT.BlazorAnalyzer.BlazorErrorHandlingAnalyzerTests;

/// <summary>The two remedies the rules recommend, a catch and an ErrorBoundary, silence them for any method body.</summary>
public sealed class ContainmentPropertyTests
{
    [Fact]
    public async Task CatchThatReportsTheException_SilencesEveryUnhandledFailureRule()
    {
        await Component.Any.SampleAsync(static async component =>
        {
            // Act
            var handled = await Findings.AnalyzeAsync(component.ToSource(component.RenderMembers(Component.HandledBody)));

            // Assert
            handled.Should().NotContain(static finding => finding.StartsWith("NTBA0002") || finding.StartsWith("NTBA0003") || finding.StartsWith("NTBA0004") || finding.StartsWith("NTBA0005") || finding.StartsWith("NTBA0012"));
        });
    }

    [Fact]
    public async Task ErrorBoundaryAroundTheContent_SilencesTheBoundaryRules()
    {
        await Component.Any.SampleAsync(static async component =>
        {
            // Arrange
            const string boundary = """
                __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                {
                    __builder2.OpenElement(2, "button");
                    __builder2.AddAttribute(3, "onclick", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create<global::Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this, HandleClick));
                    __builder2.CloseElement();
                }));
                __builder.CloseComponent();
                """;

            // Act
            var uncovered = await Findings.AnalyzeAsync(component.ToSource(component.RenderMembers()));
            var covered = await Findings.AnalyzeAsync(component.ToSource(component.RenderMembers(), boundary));

            // Assert
            uncovered.Should().Contain(static finding => finding.StartsWith("NTBA0001"));
            covered.Should().NotContain(static finding => finding.StartsWith("NTBA0001") || finding.StartsWith("NTBA0002"));
        });
    }
}
