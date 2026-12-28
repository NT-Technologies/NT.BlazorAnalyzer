using System.Collections.Immutable;
using Microsoft.CodeAnalysis.Text;

namespace NT.BlazorAnalyzer.RazorMarkupAnalyzerTests;

public sealed class AnalyzeTests
{
    [Fact]
    public void Analyze_WithMissingSource_ReturnsNull()
    {
        // Act
        var analysis = RazorMarkupAnalyzer.Analyze(
            "Components/Test.razor",
            _ => null,
            ImmutableHashSet<string>.Empty);

        // Assert
        analysis.Should().BeNull();
    }

    [Fact]
    public void Analyze_IgnoresCommentsAndDirectiveBlocks_AndCapturesHtmlInteractiveRegions()
    {
        // Arrange
        var markup = """
            @* razor comment with <button @onclick="Ignored"></button> *@
            <!-- html comment with <input @bind-Value="Ignored" /> -->
            @code {
                // line comment
                /* block comment */
                var text = "<div></div>";
                if (text == "{")
                {
                    text = "}";
                }
            }
            <button @onclick="HandleClick">Click</button>
            <input @bind-Value="CurrentValue" disabled />
            """;

        // Act
        var analysis = RazorMarkupAnalyzer.Analyze(
            SourceText.From(markup),
            "Components/Test.razor",
            ImmutableHashSet<string>.Empty);

        // Assert
        analysis.HasBoundaryRoot.Should().BeFalse();
        analysis.HtmlInteractiveRegions.Length.Should().Be(2);
        analysis.HtmlInteractiveRegions.Should().AllSatisfy(region => (region.DiagnosticLocation.SourceSpan.Length >= 0).Should().BeTrue());
        analysis.HtmlInteractiveRegions[0].TagName.Should().Be("button");
        analysis.HtmlInteractiveRegions[1].TagName.Should().Be("input");
    }

    [Fact]
    public void Analyze_CapturesComponentRoots_AndBindLocation_ForNamespacedComponents()
    {
        // Arrange
        var markup = """
            <TestComponents.EditorForm @bind-Value="CurrentValue" />
            <EditorToolbar Changed="HandleChanged" Title=@($"Edit {CurrentValue}") Visible />
            """;

        // Act
        var analysis = RazorMarkupAnalyzer.Analyze(
            SourceText.From(markup),
            "Components/EditPage.razor",
            ImmutableHashSet<string>.Empty);

        // Assert
        analysis.ComponentRoots.Length.Should().Be(2);
        analysis.ComponentRoots[0].TagName.Should().Be("TestComponents.EditorForm");
        analysis.ComponentRoots[0].BindingLocation.Should().NotBeNull();
        analysis.ComponentRoots[1].TagName.Should().Be("EditorToolbar");
        analysis.ComponentRoots[1].RootLocation.Should().NotBeNull();
    }

    [Fact]
    public void Analyze_RecognizesBoundaryRoots_AndErrorContent_WithKey()
    {
        // Arrange
        var markup = """
            <TestComponents.CustomBoundary @key="CurrentRoute">
                <button @onclick="HandleClick">Click</button>
                <ErrorContent>
                    <p>Failed</p>
                </ErrorContent>
            </TestComponents.CustomBoundary>
            """;

        // Act
        var analysis = RazorMarkupAnalyzer.Analyze(
            SourceText.From(markup),
            "Components/ProtectedPage.razor",
            ImmutableHashSet.Create("CustomBoundary"));

        // Assert
        analysis.HasBoundaryRoot.Should().BeTrue();
        analysis.BoundaryRootHasErrorContent.Should().BeTrue();
        analysis.BoundaryRootIsKeyed.Should().BeTrue();
        analysis.HtmlInteractiveRegions.Should().BeEmpty();
        analysis.BoundaryRootLocation.Should().NotBeNull();
    }

    [Fact]
    public void Analyze_RecognizesKnownBoundaryName_AndCapturesProtectedDynamicComponentType()
    {
        // Arrange
        var markup = """
            <NTErrorBoundary>
                <TnTForm>
                    <DynamicComponent Type="FormComponentType" Parameters="Parameters" />
                </TnTForm>
            </NTErrorBoundary>
            """;

        // Act
        var analysis = RazorMarkupAnalyzer.Analyze(
            SourceText.From(markup),
            "Components/FormDialog.razor",
            ImmutableHashSet.Create("NTErrorBoundary"));

        // Assert
        analysis.HasBoundaryRoot.Should().BeTrue();
        analysis.BoundaryProtectedDynamicComponentTypeParameters.Should().Contain("FormComponentType");
    }

    [Fact]
    public void Analyze_DoesNotRecognizeBoundaryByNameConventionOnly()
    {
        // Arrange
        var markup = """
            <FakeErrorBoundary>
                <button @onclick="HandleClick">Click</button>
            </FakeErrorBoundary>
            """;

        // Act
        var analysis = RazorMarkupAnalyzer.Analyze(
            SourceText.From(markup),
            "Components/FakeBoundaryPage.razor",
            ImmutableHashSet<string>.Empty);

        // Assert
        analysis.HasBoundaryRoot.Should().BeFalse();
        analysis.HtmlInteractiveRegions.Should().ContainSingle();
    }

    [Fact]
    public void Analyze_LeavesBoundaryRootMissingErrorContent_WhenInnerBoundaryExistsWithoutFallback()
    {
        // Arrange
        var markup = """
            <ErrorBoundary>
                <ChildContent>
                    <ErrorBoundary />
                </ChildContent>
            </ErrorBoundary>
            """;

        // Act
        var analysis = RazorMarkupAnalyzer.Analyze(
            SourceText.From(markup),
            "Components/BoundaryPage.razor",
            ImmutableHashSet<string>.Empty);

        // Assert
        analysis.HasBoundaryRoot.Should().BeTrue();
        analysis.BoundaryRootHasErrorContent.Should().BeFalse();
    }

    [Fact]
    public void Analyze_Ignores_PageTitle_And_HeadContent_ComponentRoots()
    {
        // Arrange
        var markup = """
            <PageTitle>Title</PageTitle>
            <HeadContent>
                <meta />
            </HeadContent>
            <SectionHeader />
            """;

        // Act
        var analysis = RazorMarkupAnalyzer.Analyze(
            SourceText.From(markup),
            "Components/HeaderPage.razor",
            ImmutableHashSet<string>.Empty);

        // Assert
        analysis.ComponentRoots.Should().ContainSingle();
        analysis.ComponentRoots[0].TagName.Should().Be("SectionHeader");
    }

    [Fact]
    public void Analyze_WithTrailingDotTagName_DoesNotThrow()
    {
        // Act
        var analysis = RazorMarkupAnalyzer.Analyze(SourceText.From("<Foo.>"), "Components/Test.razor", ImmutableHashSet<string>.Empty);

        // Assert
        analysis.Should().NotBeNull();
    }

    [Fact]
    public void Analyze_WithUnclosedVoidElement_StillDetectsBoundaryRoot()
    {
        // Arrange
        var markup = "<br>\n<ErrorBoundary><button @onclick=\"X\"></button></ErrorBoundary>";

        // Act
        var analysis = RazorMarkupAnalyzer.Analyze(SourceText.From(markup), "Components/Test.razor", ImmutableHashSet<string>.Empty);

        // Assert
        analysis.HasBoundaryRoot.Should().BeTrue();
    }

    [Fact]
    public void Analyze_WithGenericTypeInDirectiveLine_DoesNotTreatItAsComponentTag()
    {
        // Arrange
        var markup = "@inject ILogger<Index> Log\n<ErrorBoundary><button @onclick=\"X\"></button></ErrorBoundary>";

        // Act
        var analysis = RazorMarkupAnalyzer.Analyze(SourceText.From(markup), "Components/Test.razor", ImmutableHashSet<string>.Empty);

        // Assert
        analysis.HasBoundaryRoot.Should().BeTrue();
    }

    [Theory]
    [InlineData("<input @bind=\"x\" />")]
    [InlineData("<input @bind=\"x\" @bind:event=\"oninput\" />")]
    public void Analyze_WithPlainBind_CapturesHtmlInteractiveRegion(string markup)
    {
        // Act
        var analysis = RazorMarkupAnalyzer.Analyze(SourceText.From(markup), "Components/Test.razor", ImmutableHashSet<string>.Empty);

        // Assert
        analysis.HtmlInteractiveRegions.Should().ContainSingle();
    }

    [Theory]
    [InlineData("@for (var i = 0; i < count; i++)")]
    [InlineData("@for (var i = 0; i<count; i++)")]
    [InlineData("@if (count < 3)")]
    public void Analyze_WithComparisonInRazorCode_DoesNotTreatItAsATag(string statement)
    {
        // Act
        var analysis = RazorMarkupAnalyzer.Analyze(
            SourceText.From($"{statement} {{ <ErrorBoundary><Child /></ErrorBoundary> }} <button @onclick=\"Save\"></button>"),
            "Page.razor",
            ImmutableHashSet<string>.Empty);

        // Assert
        analysis.BoundaryProtectedComponentNames.Should().Equal("Child");
        analysis.ComponentRoots.Should().BeEmpty();
        analysis.HtmlInteractiveRegions.Should().ContainSingle().Which.TagName.Should().Be("button");
    }
}
