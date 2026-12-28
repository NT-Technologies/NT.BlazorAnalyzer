using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using NT.BlazorAnalyzer.Support;

namespace NT.BlazorAnalyzer.RazorMarkupAnalyzerTests;

public sealed class ParserHelpersTests
{
    [Fact]
    public void SkipHelpers_HandleFoundAndMissingTerminators()
    {
        // Act & Assert
        ((int)AnalyzerWhiteBoxTestHarness.InvokeRazorAnalyzer("SkipUntil", "ab*@c", 0, "*@")!).Should().Be(4);
        ((int)AnalyzerWhiteBoxTestHarness.InvokeRazorAnalyzer("SkipUntil", "text", 0, "-->")!).Should().Be(4);
        ((bool)AnalyzerWhiteBoxTestHarness.InvokeRazorAnalyzer("StartsWithDirectiveBlock", "@code { }", 0, "code", -1)!).Should().BeTrue();
        ((bool)AnalyzerWhiteBoxTestHarness.InvokeRazorAnalyzer("StartsWithDirectiveBlock", "@code x", 0, "code", -1)!).Should().BeFalse();
        ((int)AnalyzerWhiteBoxTestHarness.InvokeRazorAnalyzer("SkipQuotedString", "\"a\\\"b\"", 0)!).Should().Be(5);
        ((int)AnalyzerWhiteBoxTestHarness.InvokeRazorAnalyzer("SkipQuotedString", "\"abc", 0)!).Should().Be(3);
        ((int)AnalyzerWhiteBoxTestHarness.InvokeRazorAnalyzer("SkipLineComment", "//x\nz", 2)!).Should().Be(3);
        ((int)AnalyzerWhiteBoxTestHarness.InvokeRazorAnalyzer("SkipLineComment", "//xyz", 2)!).Should().Be(5);
        ((int)AnalyzerWhiteBoxTestHarness.InvokeRazorAnalyzer("SkipBlockComment", "/*x*/z", 2)!).Should().Be(4);
        ((int)AnalyzerWhiteBoxTestHarness.InvokeRazorAnalyzer("SkipBlockComment", "/*xx", 2)!).Should().Be(3);
    }

    [Fact]
    public void TryParseTag_AndParseAttributes_HandleEdgeCases()
    {
        // Arrange
        var parseTagMethod = typeof(RazorMarkupAnalyzer).GetMethod("TryParseTag", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        var parameters = new object?[] { "<Button Visible Title=@($\"X {1}\") disabled />", 0, null };

        // Act
        var parsed = (bool)parseTagMethod.Invoke(null, parameters)!;

        // Assert
        parsed.Should().BeTrue();

        var tag = parameters[2]!;
        AnalyzerWhiteBoxTestHarness.GetProperty<string>(tag, "Name").Should().Be("Button");
        AnalyzerWhiteBoxTestHarness.GetProperty<bool>(tag, "IsSelfClosing").Should().BeTrue();
        var attributes = tag.GetType().GetProperty("Attributes")!.GetValue(tag)!;
        ((int)attributes.GetType().GetProperty("Length")!.GetValue(attributes)!).Should().Be(3);

        // Arrange
        var invalidParameters = new object?[] { "< >", 0, null };

        // Act & Assert
        ((bool)parseTagMethod.Invoke(null, invalidParameters)!).Should().BeFalse();

        // Act
        var parsedAttributes = typeof(RazorMarkupAnalyzer)
            .GetMethod("ParseAttributes", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
            .Invoke(null, [" disabled value=@(1 + 2) data-value=test ", 0, 39])!;

        // Assert
        ((int)parsedAttributes!.GetType().GetProperty("Length")!.GetValue(parsedAttributes)!).Should().Be(3);
    }

    [Fact]
    public void HtmlLocationHelpers_PreferEventThenBind_AndSupportNullAttributes()
    {
        // Arrange
        var markup = "<input @onclick=\"Save\" @bind-Value=\"CurrentValue\" />";
        var sourceText = SourceText.From(markup);

        var parseTagMethod = typeof(RazorMarkupAnalyzer).GetMethod("TryParseTag", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        var parseParameters = new object?[] { markup, 0, null };

        // Act & Assert
        ((bool)parseTagMethod.Invoke(null, parseParameters)!).Should().BeTrue();

        // Arrange
        var tag = parseParameters[2]!;
        var attributes = tag.GetType().GetProperty("Attributes")!.GetValue(tag)!;

        var tryGetHtmlInteractiveLocation = typeof(RazorMarkupAnalyzer)
            .GetMethod("TryGetHtmlInteractiveLocation", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        var args = new object?[] { attributes, sourceText, "Page.razor", null };

        // Act & Assert
        ((bool)tryGetHtmlInteractiveLocation.Invoke(null, args)!).Should().BeTrue();
        var location = (Location)args[3]!;
        location.SourceSpan.Start.Should().Be(markup.IndexOf("@onclick", StringComparison.Ordinal));

        // Arrange
        var noAttributes = ImmutableArray<RazorMarkupRegion>.Empty;
        var createLocation = typeof(RazorMarkupAnalyzer)
            .GetMethod("TryCreateAttributeLocation", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;

        // Act & Assert
        createLocation.Invoke(null, [sourceText, "Page.razor", null]).Should().BeNull();

        // Arrange
        var bindOnlyMarkup = "<input @bind-Value=\"CurrentValue\" />";
        var bindParseParameters = new object?[] { bindOnlyMarkup, 0, null };

        // Act & Assert
        ((bool)parseTagMethod.Invoke(null, bindParseParameters)!).Should().BeTrue();

        // Arrange
        var bindTag = bindParseParameters[2]!;
        var bindAttributes = bindTag.GetType().GetProperty("Attributes")!.GetValue(bindTag)!;
        var bindArgs = new object?[] { bindAttributes, SourceText.From(bindOnlyMarkup), "Page.razor", null };

        // Act & Assert
        ((bool)tryGetHtmlInteractiveLocation.Invoke(null, bindArgs)!).Should().BeTrue();
        bindArgs[3].Should().NotBeNull();

        // Act
        var emptyAttributes = AnalyzerWhiteBoxTestHarness.GetRazorAnalyzerMethod("ParseAttributes", 3)
            .Invoke(null, ["", 0, 0])!;

        // Assert
        var emptyArgs = new object?[] { emptyAttributes, SourceText.From("<div></div>"), "Page.razor", null };
        ((bool)tryGetHtmlInteractiveLocation.Invoke(null, emptyArgs)!).Should().BeFalse();

    }

    [Fact]
    public void Analyze_AndParserHelpers_CoverInvalidTags_UnmatchedClosures_AndDanglingAttributes()
    {
        // Act
        var analysis = RazorMarkupAnalyzer.Analyze(
            SourceText.From("<?xml version=\"1.0\"?>< > </Missing><button @onclick=\"Save\"></button>"),
            "Page.razor",
            ImmutableHashSet<string>.Empty);

        // Assert
        analysis.HtmlInteractiveRegions.Should().ContainSingle();

        // Arrange
        var parseAttributes = AnalyzerWhiteBoxTestHarness.GetRazorAnalyzerMethod("ParseAttributes", 3);

        // Act
        var dangling = parseAttributes.Invoke(null, [" = value @bind-Value= ", 0, 21])!;

        // Assert
        ((int)dangling.GetType().GetProperty("Length")!.GetValue(dangling)!).Should().Be(2);

        // Arrange
        var closeTag = AnalyzerWhiteBoxTestHarness.GetRazorAnalyzerMethod("CloseTag", 2);
        var stackType = typeof(Stack<>).MakeGenericType(typeof(RazorMarkupAnalyzer).GetNestedType("TagFrame", System.Reflection.BindingFlags.NonPublic)!);
        var stack = Activator.CreateInstance(stackType)!;
        var tagFrameType = typeof(RazorMarkupAnalyzer).GetNestedType("TagFrame", System.Reflection.BindingFlags.NonPublic)!;
        var ctor = tagFrameType.GetConstructors(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public).Single();

        // Act
        stackType.GetMethod("Push")!.Invoke(stack, [ctor.Invoke(["Outer", false, false])]);
        closeTag.Invoke(null, [stack, "Missing"]);

        // Assert
        ((int)stackType.GetProperty("Count")!.GetValue(stack)!).Should().Be(0);
    }
}
