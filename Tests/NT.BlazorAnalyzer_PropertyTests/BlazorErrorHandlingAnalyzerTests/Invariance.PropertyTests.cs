using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace NT.BlazorAnalyzer.BlazorErrorHandlingAnalyzerTests;

/// <summary>Changes to the source that mean nothing must not change what is reported, only where.</summary>
public sealed class InvariancePropertyTests
{
    [Fact]
    public async Task MemberOrder_DoesNotChangeTheDiagnostics()
    {
        await Component.Any.SelectMany(static component => Gen.Shuffle(component.RenderMembers().ToArray()), static (component, shuffled) => (component, shuffled)).SampleAsync(static async (component, shuffled) =>
        {
            // Act
            var original = await Findings.AnalyzeAsync(component.ToSource(component.RenderMembers()));
            var reordered = await Findings.AnalyzeAsync(component.ToSource(shuffled));

            // Assert
            reordered.Should().Equal(original);
        });
    }

    [Fact]
    public async Task CommentsAndLineBreaksBetweenTokens_DoNotChangeTheDiagnostics()
    {
        await Gen.Select(Component.Any, Gen.Bool.Array[7, 13]).SampleAsync(static async (component, pattern) =>
        {
            // Arrange
            var source = component.ToSource(component.RenderMembers());
            var root = CSharpSyntaxTree.ParseText(source.Text).GetRoot();
            var note = SyntaxFactory.ParseTrailingTrivia(" /* note */\n");
            var position = 0;
            var annotated = root.ReplaceTokens(root.DescendantTokens(), (_, token) => pattern[position++ % pattern.Length] ? token.WithTrailingTrivia(token.TrailingTrivia.InsertRange(0, note)) : token);

            // Act
            var original = await Findings.AnalyzeAsync(source);
            var commented = await Findings.AnalyzeAsync(source with { Text = annotated.ToFullString() });

            // Assert
            commented.Should().Equal(original);
        });
    }

    [Fact]
    public async Task FileOrderAndConcurrency_DoNotChangeTheDiagnostics()
    {
        var files = Component.Any.Array[2, 4].SelectMany(
            static components => Gen.Shuffle(components.Select(static (component, index) => component with { Name = "Generated" + index }).Select(static component => component.ToSource(component.RenderMembers())).ToArray()),
            static (_, shuffled) => shuffled);

        await files.SampleAsync(static async shuffled =>
        {
            // Act
            var sequential = await Findings.AnalyzeAsync([.. shuffled.OrderBy(static file => file.Path, StringComparer.Ordinal)], concurrentAnalysis: false);
            var concurrent = await Findings.AnalyzeAsync(shuffled, concurrentAnalysis: true);

            // Assert
            concurrent.Should().Equal(sequential);
        });
    }

    [Fact]
    public async Task FileOrder_DoesNotChangeTheDiagnosticsOfComponentsThatRenderEachOther()
    {
        await Gen.SelectMany(Gen.Int[2, 5], static count => Gen.Select(Gen.Bool.Array[count * count], Gen.Bool.Array[count * count], Gen.Bool.Array[count])).Select(static graph => RenderGraph(graph.Item1, graph.Item2, graph.Item3)).SampleAsync(static async files =>
        {
            // Act
            var forward = await Findings.AnalyzeAsync(files);
            var backward = await Findings.AnalyzeAsync([.. files.Reverse()]);

            // Assert
            backward.Should().Equal(forward);
        });
    }

    /// <summary>Components that render each other, or themselves, wherever <paramref name="renders"/> says so, inside an ErrorBoundary or not.</summary>
    private static SourceFile[] RenderGraph(bool[] renders, bool[] covered, bool[] interactive) =>
    [
        .. Enumerable.Range(0, interactive.Length).Select(owner =>
        {
            var children = Enumerable.Range(0, interactive.Length).Where(child => renders[(owner * interactive.Length) + child]).Select(child => covered[(owner * interactive.Length) + child]
                ? $$"""
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                    __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) => { __builder2.OpenComponent<global::TestComponents.C{{child}}>(2); __builder2.CloseComponent(); }));
                    __builder.CloseComponent();
                    """
                : $"__builder.OpenComponent<global::TestComponents.C{child}>(0); __builder.CloseComponent();");
            var renderTree = string.Join("\n", children.Prepend(TestComponentSources.ButtonRenderTree));
            const string members = "private void HandleClick() => throw new global::System.InvalidOperationException();";

            return interactive[owner]
                ? TestComponentSources.CreateInteractiveComponent($"C{owner}", renderTree, members)
                : TestComponentSources.CreateStaticComponent($"C{owner}", renderTree, members);
        })
    ];
}
