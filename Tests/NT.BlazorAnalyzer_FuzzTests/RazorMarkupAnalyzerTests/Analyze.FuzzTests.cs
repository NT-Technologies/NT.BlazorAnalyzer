using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace NT.BlazorAnalyzer.RazorMarkupAnalyzerTests;

/// <summary>Any text can be in a <c>.razor</c> file while someone types: it is read without an exception, and every location is inside it.</summary>
internal static class AnalyzeFuzzTests
{
    public static void RazorMarkup(ReadOnlySpan<byte> data)
    {
        var markup = Encoding.UTF8.GetString(data);
        var analysis = RazorMarkupAnalyzer.Analyze(SourceText.From(markup), "Page.razor", ImmutableHashSet<string>.Empty);

        foreach (var location in analysis.ComponentRoots.SelectMany(static root => new[] { root.RootLocation, root.BindingLocation })
            .Concat(analysis.HtmlInteractiveRegions.Select(static region => region.DiagnosticLocation))
            .Append(analysis.BoundaryRootLocation)
            .OfType<Location>())
        {
            location.SourceSpan.End.Should().BeLessThanOrEqualTo(markup.Length);
        }

        // The ErrorContent fix looks for the end of the boundary the analyzer found.
        if (analysis.BoundaryRootLocation is { } boundary)
        {
            RazorMarkupAnalyzer.FindClosingTag(markup, boundary.SourceSpan.Start, out _).Should().BeLessThan(markup.Length);
        }
    }
}
