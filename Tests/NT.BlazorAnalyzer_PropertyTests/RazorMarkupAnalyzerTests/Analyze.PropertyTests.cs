using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace NT.BlazorAnalyzer.RazorMarkupAnalyzerTests;

public sealed class AnalyzePropertyTests
{
    /// <summary>Markup with a stray fragment typed into the middle, or cut off there, as an IDE sees it on each keystroke.</summary>
    private static readonly Gen<string> BrokenMarkup =
        from markup in Markup.Content
        from position in Gen.Int[0, markup.Length]
        from fragment in Gen.OneOf("", "<", ">", "</", "\"", "'", "=", "@", "@*", "<!--", "{", "@code {", "@page", "\\", "é", "\0")
        from isCutOff in Gen.Bool
        select markup[..position] + fragment + (isCutOff ? string.Empty : markup[position..]);

    [Fact]
    public void EveryLocation_CoversTheNameItReports()
    {
        BrokenMarkup.Sample(static markup =>
        {
            // Act
            var analysis = Analyze(markup);

            // Assert
            analysis.ComponentRoots.Should().AllSatisfy(root => TextAt(markup, root.RootLocation).Should().Be(root.TagName));
            analysis.ComponentRoots.Where(static root => root.BindingLocation is not null).Should().AllSatisfy(root => TextAt(markup, root.BindingLocation!).Should().StartWith("@bind"));
            analysis.HtmlInteractiveRegions.Should().AllSatisfy(region => TextAt(markup, region.DiagnosticLocation).Should().MatchRegex("^@(on|bind)"));

            if (analysis.BoundaryRootLocation is { } boundary)
            {
                TextAt(markup, boundary).Should().EndWith("ErrorBoundary");
            }
        }, iter: 2000);
    }

    [Fact]
    public void ErrorBoundaryAroundAnyContent_LeavesNothingUncovered()
    {
        Markup.Content.Sample(static content =>
        {
            // Act
            var analysis = Analyze($"<ErrorBoundary>{content}</ErrorBoundary>");

            // Assert
            analysis.HasBoundaryRoot.Should().BeTrue();
            Roots(analysis).Should().BeEmpty();
        }, iter: 2000);
    }

    [Theory]
    [InlineData("@*", "*@")]
    [InlineData("<!--", "-->")]
    public void CommentBetweenElements_ChangesNothingButPositions(string open, string close)
    {
        Gen.Select(Markup.Content, Markup.CommentText, Markup.Content).Sample((before, comment, after) =>
        {
            // Act
            var without = Analyze(before + after);
            var with = Analyze($"{before}{open}{comment}{close}{after}");

            // Assert
            Roots(with).Should().Equal(Roots(without));
            with.HasBoundaryRoot.Should().Be(without.HasBoundaryRoot);
        }, iter: 2000);
    }

    [Fact]
    public void FragmentsSideBySide_ReportTheRootsOfEachInTurn()
    {
        Gen.Select(Markup.Content, Markup.Content).Sample(static (first, second) =>
        {
            // Act
            var together = Analyze(first + second);

            // Assert
            Roots(together).Should().Equal([.. Roots(Analyze(first)), .. Roots(Analyze(second))]);
        }, iter: 2000);
    }

    private static RazorMarkupAnalysis Analyze(string markup) =>
        RazorMarkupAnalyzer.Analyze(SourceText.From(markup), "Page.razor", ImmutableHashSet<string>.Empty);

    private static string TextAt(string markup, Location location) =>
        markup.Substring(location.SourceSpan.Start, location.SourceSpan.Length);

    /// <summary>The names of the uncovered regions and roots, in the order they appear.</summary>
    private static string[] Roots(RazorMarkupAnalysis analysis) =>
    [
        .. analysis.HtmlInteractiveRegions.Select(static region => (region.DiagnosticLocation.SourceSpan.Start, region.TagName))
            .Concat(analysis.ComponentRoots.Select(static root => (root.RootLocation.SourceSpan.Start, root.TagName)))
            .OrderBy(static root => root.Start)
            .Select(static root => root.TagName)
    ];
}
