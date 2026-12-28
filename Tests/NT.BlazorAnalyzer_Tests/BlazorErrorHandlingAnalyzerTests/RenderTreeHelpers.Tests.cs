using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NT.BlazorAnalyzer.Support;

namespace NT.BlazorAnalyzer.BlazorErrorHandlingAnalyzerTests;

public sealed class RenderTreeHelpersTests
{
    [Fact]
    public void TryGetComponentInteractiveRegionKind_ClassifiesCallbacksAndBindings()
    {
        // Act & Assert
        GetInteractiveRegionKind("""__builder.AddAttribute(0, "OnSave", HandleSave);""").Should().Be(InteractiveRenderRegionKind.ComponentCallback);
        GetInteractiveRegionKind("""__builder.AddAttribute(0, "OnSave", (Action)HandleSave);""").Should().Be(InteractiveRenderRegionKind.ComponentCallback);
        GetInteractiveRegionKind("""__builder.AddAttribute(0, "OnSave", EventCallback.Factory.Create(this, HandleSave));""").Should().Be(InteractiveRenderRegionKind.ComponentCallback);
        GetInteractiveRegionKind("""__builder.AddAttribute(0, "OnSave", () => HandleSave());""").Should().Be(InteractiveRenderRegionKind.ComponentCallback);
        GetInteractiveRegionKind("""__builder.AddAttribute(0, "OnSave", delegate { HandleSave(); });""").Should().Be(InteractiveRenderRegionKind.ComponentCallback);
        GetInteractiveRegionKind("""__builder.AddAttribute(0, "ValueChanged", EventCallback.Factory.CreateBinder(this, __value => currentValue = __value, currentValue));""").Should().Be(InteractiveRenderRegionKind.ComponentBinding);
        GetInteractiveRegionKind("""__builder.AddAttribute(0, "ValueChanged", (Action<string>)HandleChange);""").Should().Be(InteractiveRenderRegionKind.ComponentBinding);
        GetInteractiveRegionKind("""__builder.AddAttribute(0, "ValueChanged", EventCallback.Factory.Create<string>(this, HandleChange));""").Should().Be(InteractiveRenderRegionKind.ComponentBinding);
        GetInteractiveRegionKind("""__builder.AddAttribute(0, "ChildContent", (RenderFragment)(__builder2 => { }));""").Should().BeNull();
        GetInteractiveRegionKind("""__builder.AddAttribute(0, "RowTemplate", (RenderFragment<string>)(_ => __builder2 => { }));""").Should().BeNull();
        GetInteractiveRegionKind("""__builder.AddAttribute(0, "Plain", 42);""").Should().BeNull();
        GetInteractiveRegionKind("""__builder.AddAttribute(0, dynamicAttributeName, HandleSave);""").Should().Be(InteractiveRenderRegionKind.ComponentCallback);
        GetInteractiveRegionKind("""__builder.AddAttribute(0, "OnSave");""").Should().BeNull();
    }

    [Fact]
    public void IsBindingGeneratedComponentCallback_DetectsSupportedChangedPatterns()
    {
        // Act & Assert
        IsBindingCallback("""__builder.AddAttribute(0, "OnSave", HandleSave);""").Should().BeFalse();
        IsBindingCallback("""__builder.AddAttribute(0, "ValueChanged", EventCallback.Factory.CreateBinder(this, __value => currentValue = __value, currentValue));""").Should().BeTrue();
        IsBindingCallback("""__builder.AddAttribute(0, "ValueChanged", (Action<string>)HandleChange);""").Should().BeTrue();
        IsBindingCallback("""__builder.AddAttribute(0, "ValueChanged", EventCallback.Factory.Create<string>(this, HandleChange));""").Should().BeTrue();
        IsBindingCallback("""__builder.AddAttribute(0, "ValueChanged", 42);""").Should().BeFalse();
        IsBindingCallback("""__builder.AddAttribute(0, dynamicAttributeName, EventCallback.Factory.Create<string>(this, HandleChange));""").Should().BeFalse();
        IsBindingCallback("""__builder.AddAttribute(0, "ValueChanged");""").Should().BeFalse();
    }

    [Fact]
    public void AttributeAndElementNameHelpers_HandleConstantAndDynamicArguments()
    {
        // Arrange
        var attributeContext = AnalyzerWhiteBoxTestHarness.CreateRenderTreeContext(
            """
            __builder.AddAttribute(0, "OnSave", HandleSave);
            __builder.AddAttribute(1, dynamicAttributeName, HandleSave);
            __builder.AddAttribute(2, "OnSave");
            __builder.OpenElement(3, "button");
            __builder.OpenElement(4, dynamicElementName);
            __builder.OpenElement(5);
            """);

        var constantAttribute = attributeContext.FindInvocation("AddAttribute", "\"OnSave\", HandleSave");
        var dynamicAttribute = attributeContext.FindInvocation("AddAttribute", "dynamicAttributeName");
        var shortAttribute = attributeContext.FindInvocation("AddAttribute", "\"OnSave\")");
        var constantElement = attributeContext.FindInvocation("OpenElement", "\"button\"");
        var dynamicElement = attributeContext.FindInvocation("OpenElement", "dynamicElementName");
        var shortElement = attributeContext.FindInvocation("OpenElement", "(5)");

        // Act & Assert
        InvokeTryGetAttributeName(constantAttribute, attributeContext).Should().Be("OnSave");
        InvokeTryGetAttributeName(dynamicAttribute, attributeContext).Should().BeNull();
        InvokeTryGetAttributeName(shortAttribute, attributeContext).Should().Be("OnSave");
        InvokeTryGetElementName(constantElement, attributeContext).Should().Be("button");
        InvokeTryGetElementName(dynamicElement, attributeContext).Should().BeNull();
        InvokeTryGetElementName(shortElement, attributeContext).Should().BeNull();
    }

    [Fact]
    public void GetValueExpressionType_PrefersDirectType_ThenConvertedType_AndHandlesUnknown()
    {
        // Arrange
        var context = AnalyzerWhiteBoxTestHarness.CreateRenderTreeContext(
            """
            __builder.AddAttribute(0, "OnSave", (Action)HandleSave);
            Action callback = () => HandleSave();
            __builder.AddAttribute(1, "Value", unknownValue);
            """);

        var directTypeExpression = context.FindInvocation("AddAttribute", "(Action)HandleSave").ArgumentList.Arguments[2].Expression;
        var convertedTypeExpression = context.FindExpression("() => HandleSave()");
        var foreignContext = AnalyzerWhiteBoxTestHarness.CreateRenderTreeContext("""__builder.AddAttribute(0, "Value", unknownValue);""");
        var foreignExpression = foreignContext.FindInvocation("AddAttribute", "unknownValue").ArgumentList.Arguments[2].Expression;

        // Act & Assert
        (InvokeGetValueExpressionType(directTypeExpression, context)?.ToDisplayString()).Should().Be("System.Action");
        (InvokeGetValueExpressionType(convertedTypeExpression, context)?.ToDisplayString()).Should().Be("System.Action");
        InvokeGetValueExpressionType(foreignExpression, context).Should().BeNull();
    }

    [Fact]
    public void IsCreateBinderInvocation_DetectsMemberAccessAndResolvedMethodName()
    {
        // Arrange
        var context = AnalyzerWhiteBoxTestHarness.CreateRenderTreeContext(
            """
            var binder = EventCallback.Factory.CreateBinder(this, __value => currentValue = __value, currentValue);
            var local = CreateBinder();
            var other = OtherMethod();
            """);

        var memberAccessInvocation = context.Root.DescendantNodes()
            .OfType<InvocationExpressionSyntax>()
            .Single(invocation => invocation.ToString().Contains("Factory.CreateBinder", StringComparison.Ordinal));
        var localMethodInvocation = context.Root.DescendantNodes()
            .OfType<InvocationExpressionSyntax>()
            .Single(invocation => string.Equals(invocation.ToString(), "CreateBinder()", StringComparison.Ordinal));
        var otherInvocation = context.Root.DescendantNodes()
            .OfType<InvocationExpressionSyntax>()
            .Single(invocation => string.Equals(invocation.ToString(), "OtherMethod()", StringComparison.Ordinal));

        // Act & Assert
        InvokeIsCreateBinderInvocation(memberAccessInvocation, context).Should().BeTrue();
        InvokeIsCreateBinderInvocation(localMethodInvocation, context).Should().BeTrue();
        InvokeIsCreateBinderInvocation(otherInvocation, context).Should().BeFalse();
    }

    [Fact]
    public void MapUncoveredRegionsToRazorLocations_MapsMatchingAndFallbackLocations()
    {
        // Arrange
        var htmlMarkup = "<button @onclick=\"Save\"></button>";
        var componentMarkup = "<Form.Editor @bind-Value=\"CurrentValue\" /><Toolbar />";
        var htmlLocation = AnalyzerWhiteBoxTestHarness.CreateLocation("Page.razor", htmlMarkup, "@onclick");
        var bindingLocation = AnalyzerWhiteBoxTestHarness.CreateLocation("Page.razor", componentMarkup, "@bind-Value");
        var rootLocation = AnalyzerWhiteBoxTestHarness.CreateLocation("Page.razor", componentMarkup, "Toolbar");
        var analysis = new RazorMarkupAnalysis(
            hasBoundaryRoot: false,
            boundaryRootHasErrorContent: false,
            boundaryRootIsKeyed: false,
            boundaryRootLocation: null,
            htmlInteractiveRegions:
            [
                new RazorMarkupRegion(InteractiveRenderRegionKind.HtmlEventHandler, "Button", htmlLocation)
            ],
            componentRoots:
            [
                new RazorComponentRoot("Form.Editor", AnalyzerWhiteBoxTestHarness.CreateLocation("Page.razor", componentMarkup, "Editor"), bindingLocation),
                new RazorComponentRoot("Toolbar", rootLocation, bindingLocation: null)
            ]);

        var regions = ImmutableArray.Create(
            new InteractiveRenderRegion(null, null, InteractiveRenderRegionKind.HtmlEventHandler, false, "button"),
            new InteractiveRenderRegion(null, null, InteractiveRenderRegionKind.ComponentBinding, false, "Editor"),
            new InteractiveRenderRegion(null, null, InteractiveRenderRegionKind.ComponentCallback, false, "UnknownRoot"),
            new InteractiveRenderRegion(null, null, InteractiveRenderRegionKind.ComponentCallback, false, "MissingRoot"));

        // Act
        var mapped = (ImmutableArray<InteractiveRenderRegion>)AnalyzerWhiteBoxTestHarness.InvokeAnalyzer("MapUncoveredRegionsToRazorLocations", regions, analysis)!;

        // Assert
        mapped[0].DiagnosticLocation!.SourceSpan.Should().Be(htmlLocation.SourceSpan);
        mapped[1].DiagnosticLocation!.SourceSpan.Should().Be(bindingLocation.SourceSpan);
        mapped[2].DiagnosticLocation!.SourceSpan.Should().Be(rootLocation.SourceSpan);
        mapped[3].DiagnosticLocation.Should().BeNull();
    }

    [Fact]
    public void CombineRootAnalysis_HonorsGeneratedAndRazorBoundaryRules()
    {
        // Arrange
        var defaultLocation = AnalyzerWhiteBoxTestHarness.CreateLocation("Generated.razor.g.cs", "builder", "builder");
        var generatedLocation = AnalyzerWhiteBoxTestHarness.CreateLocation("Generated.razor.g.cs", "boundary", "boundary");
        var razorBoundaryLocation = AnalyzerWhiteBoxTestHarness.CreateLocation("Page.razor", "<ErrorBoundary />", "ErrorBoundary");
        var uncoveredRegions = ImmutableArray.Create(new InteractiveRenderRegion(null, defaultLocation, InteractiveRenderRegionKind.ComponentCallback, false, "Editor"));
        var emptyChildren = ImmutableHashSet<INamedTypeSymbol>.Empty;

        var generatedOnly = AnalyzerWhiteBoxTestHarness.CreatePrivateInstance(
            "RenderTreeAnalysis",
            false,
            true,
            false,
            false,
            null,
            emptyChildren,
            uncoveredRegions,
            generatedLocation);

        // Act
        var combinedWithoutRazor = AnalyzerWhiteBoxTestHarness.InvokeAnalyzer("CombineRootAnalysis", generatedOnly, null, defaultLocation)!;

        // Assert
        AnalyzerWhiteBoxTestHarness.GetProperty<bool>(combinedWithoutRazor, "HasBoundaryRoot").Should().BeFalse();
        AnalyzerWhiteBoxTestHarness.GetProperty<Location>(combinedWithoutRazor, "BoundaryRootLocation").SourceSpan.Should().Be(generatedLocation.SourceSpan);

        // Arrange
        var trustedGenerated = AnalyzerWhiteBoxTestHarness.CreatePrivateInstance(
            "RenderTreeAnalysis",
            true,
            true,
            true,
            false,
            null,
            emptyChildren,
            ImmutableArray<InteractiveRenderRegion>.Empty,
            generatedLocation);
        var trustedRazor = new RazorMarkupAnalysis(
            hasBoundaryRoot: true,
            boundaryRootHasErrorContent: true,
            boundaryRootIsKeyed: true,
            boundaryRootLocation: razorBoundaryLocation,
            htmlInteractiveRegions: ImmutableArray<RazorMarkupRegion>.Empty,
            componentRoots: ImmutableArray<RazorComponentRoot>.Empty);

        // Act
        var combinedTrusted = AnalyzerWhiteBoxTestHarness.InvokeAnalyzer("CombineRootAnalysis", trustedGenerated, trustedRazor, defaultLocation)!;

        // Assert
        AnalyzerWhiteBoxTestHarness.GetProperty<bool>(combinedTrusted, "HasBoundaryRoot").Should().BeTrue();
        AnalyzerWhiteBoxTestHarness.GetProperty<Location>(combinedTrusted, "BoundaryRootLocation").SourceSpan.Should().Be(razorBoundaryLocation.SourceSpan);

        // Arrange
        var razorOnlyBoundary = AnalyzerWhiteBoxTestHarness.CreatePrivateInstance(
            "RenderTreeAnalysis",
            false,
            true,
            true,
            true,
            null,
            emptyChildren,
            ImmutableArray<InteractiveRenderRegion>.Empty,
            generatedLocation);
        var mappedRazor = new RazorMarkupAnalysis(
            hasBoundaryRoot: true,
            boundaryRootHasErrorContent: true,
            boundaryRootIsKeyed: false,
            boundaryRootLocation: razorBoundaryLocation,
            htmlInteractiveRegions: ImmutableArray<RazorMarkupRegion>.Empty,
            componentRoots:
            [
                new RazorComponentRoot("Editor", razorBoundaryLocation, bindingLocation: null)
            ]);

        // Act
        var combinedMapped = AnalyzerWhiteBoxTestHarness.InvokeAnalyzer("CombineRootAnalysis", razorOnlyBoundary, mappedRazor, defaultLocation)!;

        // Assert
        AnalyzerWhiteBoxTestHarness.GetProperty<bool>(combinedMapped, "HasBoundaryRoot").Should().BeTrue();
        AnalyzerWhiteBoxTestHarness.GetProperty<bool>(combinedMapped, "BoundaryRootHasErrorContent").Should().BeTrue();
        AnalyzerWhiteBoxTestHarness.GetProperty<bool>(combinedMapped, "RootBoundaryIsKeyed").Should().BeFalse();
        AnalyzerWhiteBoxTestHarness.GetProperty<bool>(combinedMapped, "RootBoundaryUsesStaleRouteKey").Should().BeTrue();
    }

    [Fact]
    public void RootAnalysisState_TracksInteractiveRegionsAndBoundaryFlags()
    {
        // Arrange
        var context = AnalyzerWhiteBoxTestHarness.CreateRenderTreeContext(
            """
            __builder.AddAttribute(0, "onclick", EventCallback.Factory.Create(this, HandleSave));
            __builder.AddAttribute(1, "onclick", EventCallback.Factory.Create(this, HandleSave));
            __builder.AddAttribute(2, "ErrorContent", "ignored");
            __builder.SetKey(3, RouteData.PageType);
            """,
            extraMembers: "public Microsoft.AspNetCore.Components.RouteData RouteData { get; } = new(typeof(TestComponent), []);");

        var rootAnalysisType = typeof(BlazorErrorHandlingAnalyzer).GetNestedType("RootAnalysisState", System.Reflection.BindingFlags.NonPublic)!;
        var createElementRoot = rootAnalysisType.GetMethod("CreateElementRoot", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)!;
        var createComponentRoot = rootAnalysisType.GetMethod("CreateComponentRoot", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)!;
        var openComponent = rootAnalysisType.GetMethod("OpenComponent")!;
        var analyzeAttribute = rootAnalysisType.GetMethod("AnalyzeAttribute")!;
        var analyzeSetKey = rootAnalysisType.GetMethod("AnalyzeSetKey")!;
        var closeNode = rootAnalysisType.GetMethod("CloseNode")!;

        var errorBoundarySymbol = context.GetRequiredType("Microsoft.AspNetCore.Components.Web.ErrorBoundary");
        var customBoundarySymbol = context.GetRequiredType("TestComponents.CustomBoundaryWithBuiltInErrorContent");

        var elementRoot = createElementRoot.Invoke(null, [Location.None, "button"])!;
        var htmlAttribute = context.FindInvocations("AddAttribute", "\"onclick\"").First();

        // Act
        analyzeAttribute.Invoke(elementRoot, [htmlAttribute, context.SemanticModel, CancellationToken.None]);
        analyzeAttribute.Invoke(elementRoot, [htmlAttribute, context.SemanticModel, CancellationToken.None]);
        closeNode.Invoke(elementRoot, []);

        // Assert
        var elementRegions = (ImmutableArray<InteractiveRenderRegion>)rootAnalysisType.GetProperty("UncoveredRegions")!.GetValue(elementRoot)!;
        elementRegions.Should().ContainSingle();

        // Arrange
        var boundaryRoot = createComponentRoot.Invoke(null, [customBoundarySymbol, errorBoundarySymbol, CancellationToken.None, Location.None])!;
        var errorContentAttribute = context.FindInvocation("AddAttribute", "\"ErrorContent\"");
        var setKeyInvocation = context.FindInvocation("SetKey");

        // Act
        analyzeAttribute.Invoke(boundaryRoot, [errorContentAttribute, context.SemanticModel, CancellationToken.None]);
        analyzeSetKey.Invoke(boundaryRoot, [setKeyInvocation, context.SemanticModel, CancellationToken.None]);
        openComponent.Invoke(boundaryRoot, [errorBoundarySymbol, errorBoundarySymbol, Location.None]);
        closeNode.Invoke(boundaryRoot, []);
        closeNode.Invoke(boundaryRoot, []);

        // Assert
        ((bool)rootAnalysisType.GetProperty("HasBoundaryProtectedContent")!.GetValue(boundaryRoot)!).Should().BeTrue();
        ((bool)rootAnalysisType.GetProperty("RootBoundaryIsKeyed")!.GetValue(boundaryRoot)!).Should().BeTrue();
        ((bool)rootAnalysisType.GetProperty("HasBoundaryMissingErrorContent")!.GetValue(boundaryRoot)!).Should().BeFalse();
    }

    [Fact]
    public void HelperMethods_HandleEmptyLists_IgnoredRoots_AndForeignSyntax()
    {
        // Arrange
        var pageTitleContext = AnalyzerWhiteBoxTestHarness.CreateRenderTreeContext("""__builder.OpenComponent<PageTitle>(0);""");
        var pageTitleSymbol = pageTitleContext.GetRequiredType("Microsoft.AspNetCore.Components.Web.PageTitle");
        var errorBoundarySymbol = pageTitleContext.GetRequiredType("Microsoft.AspNetCore.Components.Web.ErrorBoundary");
        var rootAnalysisType = typeof(BlazorErrorHandlingAnalyzer).GetNestedType("RootAnalysisState", System.Reflection.BindingFlags.NonPublic)!;
        var createComponentRoot = rootAnalysisType.GetMethod("CreateComponentRoot", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)!;
        var openComponent = rootAnalysisType.GetMethod("OpenComponent")!;
        var closeNode = rootAnalysisType.GetMethod("CloseNode")!;

        // Act
        var ignoredRoot = createComponentRoot.Invoke(null, [pageTitleSymbol, errorBoundarySymbol, CancellationToken.None, Location.None])!;

        // Assert
        ((bool)rootAnalysisType.GetProperty("IgnoredRoot")!.GetValue(ignoredRoot)!).Should().BeTrue();

        // Act
        openComponent.Invoke(ignoredRoot, [pageTitleSymbol, errorBoundarySymbol, Location.None]);
        closeNode.Invoke(ignoredRoot, []);
        closeNode.Invoke(ignoredRoot, []);
        closeNode.Invoke(ignoredRoot, []);

        // Assert
        ((bool)rootAnalysisType.GetProperty("IsComplete")!.GetValue(ignoredRoot)!).Should().BeTrue();

        // Act
        var emptyHtmlLocation = AnalyzerWhiteBoxTestHarness.InvokeAnalyzer(
            "TryConsumeHtmlRegionLocation",
            new InteractiveRenderRegion(null, null, InteractiveRenderRegionKind.HtmlEventHandler, false, "button"),
            new List<RazorMarkupRegion>());
        var emptyComponentLocation = AnalyzerWhiteBoxTestHarness.InvokeAnalyzer(
            "TryConsumeComponentRootLocation",
            new InteractiveRenderRegion(null, null, InteractiveRenderRegionKind.ComponentCallback, false, "Editor"),
            new List<RazorComponentRoot>());

        // Assert
        emptyHtmlLocation.Should().BeNull();
        emptyComponentLocation.Should().BeNull();

        // Arrange
        var primaryContext = AnalyzerWhiteBoxTestHarness.CreateRenderTreeContext(
            """
            __builder.AddAttribute(0, "class", "value");
            __builder.AddAttribute(1, "ErrorContent", "value");
            var binder = OtherMethod();
            """);
        var foreignContext = AnalyzerWhiteBoxTestHarness.CreateRenderTreeContext("""__builder.AddAttribute(0, "ValueChanged", EventCallback.Factory.Create<string>(this, HandleChange));""");
        var classAttribute = primaryContext.FindInvocation("AddAttribute", "\"class\"");
        var errorContentAttribute = primaryContext.FindInvocation("AddAttribute", "\"ErrorContent\"");
        var foreignAttribute = foreignContext.FindInvocation("AddAttribute");
        var foreignValueExpression = foreignAttribute.ArgumentList.Arguments[2].Expression;
        var binderInvocation = primaryContext.Root.DescendantNodes()
            .OfType<InvocationExpressionSyntax>()
            .Single(invocation => string.Equals(invocation.ToString(), "OtherMethod()", StringComparison.Ordinal));

        // Act & Assert
        ((bool)AnalyzerWhiteBoxTestHarness.InvokeAnalyzer("HasEventAttribute", classAttribute, primaryContext.SemanticModel, CancellationToken.None)!).Should().BeFalse();
        ((bool)AnalyzerWhiteBoxTestHarness.InvokeAnalyzer("HasAttributeNamed", errorContentAttribute, primaryContext.SemanticModel, CancellationToken.None, "ErrorContent")!).Should().BeTrue();
        ((bool)AnalyzerWhiteBoxTestHarness.InvokeAnalyzer("HasAttributeNamed", classAttribute, primaryContext.SemanticModel, CancellationToken.None, "ErrorContent")!).Should().BeFalse();
        ((InteractiveRenderRegionKind?)AnalyzerWhiteBoxTestHarness.InvokeAnalyzer(
            "TryGetComponentInteractiveRegionKind",
            foreignAttribute,
            primaryContext.SemanticModel,
            CancellationToken.None)).Should().BeNull();
        ((bool)AnalyzerWhiteBoxTestHarness.InvokeAnalyzer(
            "IsBindingGeneratedComponentCallback",
            foreignAttribute,
            foreignValueExpression,
            primaryContext.SemanticModel,
            CancellationToken.None)!).Should().BeFalse();
        ((bool)AnalyzerWhiteBoxTestHarness.InvokeAnalyzer("IsCreateBinderInvocation", binderInvocation, foreignContext.SemanticModel, CancellationToken.None)!).Should().BeFalse();
    }

    [Fact]
    public void MergeRootAnalysisState_AndRenderTreeAnalysis_CoverFallbackBranches()
    {
        // Arrange
        var context = AnalyzerWhiteBoxTestHarness.CreateRenderTreeContext(
            """
            if (currentValue.Length > 0)
                __builder.OpenElement(0, "button");
            __builder.AddAttribute(1, "onclick", EventCallback.Factory.Create(this, HandleSave));
            __builder.SetKey(2, currentValue);
            __builder.CloseElement();
            """);
        var errorBoundarySymbol = context.GetRequiredType("Microsoft.AspNetCore.Components.Web.ErrorBoundary");
        var mergeMethod = AnalyzerWhiteBoxTestHarness.GetAnalyzerMethod("MergeRootAnalysisState", 8);
        var analyzeStatementsMethod = AnalyzerWhiteBoxTestHarness.GetAnalyzerMethod("AnalyzeBuildRenderTreeStatements", 5);
        var rootAnalysisType = typeof(BlazorErrorHandlingAnalyzer).GetNestedType("RootAnalysisState", System.Reflection.BindingFlags.NonPublic)!;
        var createBoundaryRoot = rootAnalysisType.GetMethod("CreateComponentRoot", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)!;
        var boundaryRoot = createBoundaryRoot.Invoke(null, [errorBoundarySymbol, errorBoundarySymbol, CancellationToken.None, Location.None])!;
        var uncoveredBuilder = ImmutableArray.CreateBuilder<InteractiveRenderRegion>();
        object?[] mergeArgs = [boundaryRoot, uncoveredBuilder, false, true, true, false, null, null];

        // Act
        mergeMethod.Invoke(null, mergeArgs);

        // Assert
        mergeArgs[6].Should().BeSameAs(errorBoundarySymbol);
        mergeArgs[7].Should().Be(Location.None);

        // Arrange
        var body = (Microsoft.CodeAnalysis.CSharp.Syntax.BlockSyntax)context.Root.DescendantNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.BlockSyntax>().Last();

        // Act
        var analysis = analyzeStatementsMethod.Invoke(null, [body.Statements, ImmutableHashSet<INamedTypeSymbol>.Empty, context.SemanticModel, errorBoundarySymbol, CancellationToken.None])!;

        // Assert
        AnalyzerWhiteBoxTestHarness.GetProperty<bool>(analysis, "HasBoundaryRoot").Should().BeFalse();
        AnalyzerWhiteBoxTestHarness.GetProperty<ImmutableArray<InteractiveRenderRegion>>(analysis, "UncoveredRegions").Should().BeEmpty();
    }

    [Fact]
    public void RemainingHelperBranches_HandleNullNames_ForeignSyntax_AndExpressionBodiedBoundaries()
    {
        // Arrange
        var context = AnalyzerWhiteBoxTestHarness.CreateRenderTreeContext(
            """
            __builder.AddAttribute(0, "onclick", EventCallback.Factory.Create(this, HandleSave));
            __builder.AddAttribute(1, "class", "card");
            __builder.AddAttribute(2, "ErrorContent");
            __builder.AddAttribute(3, "Value", 42);
            __builder.AddAttribute(4, "OnSave", EventCallback.Factory.Create<string>(this, HandleChange));
            """,
            extraTypes: """
                public sealed class ExpressionBodyBoundary : ErrorBoundary
                {
                    protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, "x");
                }
                """);
        var foreignContext = AnalyzerWhiteBoxTestHarness.CreateRenderTreeContext("""__builder.AddAttribute(0, dynamicAttributeName, HandleSave);""");
        var rootAnalysisType = typeof(BlazorErrorHandlingAnalyzer).GetNestedType("RootAnalysisState", System.Reflection.BindingFlags.NonPublic)!;
        var createElementRoot = rootAnalysisType.GetMethod("CreateElementRoot", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)!;
        var createComponentRoot = rootAnalysisType.GetMethod("CreateComponentRoot", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)!;
        var openComponent = rootAnalysisType.GetMethod("OpenComponent")!;
        var analyzeAttribute = rootAnalysisType.GetMethod("AnalyzeAttribute")!;
        var closeNode = rootAnalysisType.GetMethod("CloseNode")!;

        var errorBoundarySymbol = context.GetRequiredType("Microsoft.AspNetCore.Components.Web.ErrorBoundary");
        var expressionBodyBoundary = context.GetRequiredType("TestComponents.ExpressionBodyBoundary");
        var htmlAttribute = context.FindInvocation("AddAttribute", "\"onclick\"");
        var classAttribute = context.FindInvocation("AddAttribute", "\"class\"");
        var shortErrorContentAttribute = context.FindInvocation("AddAttribute", "\"ErrorContent\")");
        var intAttribute = context.FindInvocation("AddAttribute", "\"Value\", 42");
        var genericEventCallbackAttribute = context.FindInvocation("AddAttribute", "EventCallback.Factory.Create<string>");
        var foreignAttribute = foreignContext.FindInvocation("AddAttribute");

        // Act
        var nullNameElementRoot = createElementRoot.Invoke(null, [Location.None, null])!;
        analyzeAttribute.Invoke(nullNameElementRoot, [htmlAttribute, context.SemanticModel, CancellationToken.None]);
        closeNode.Invoke(nullNameElementRoot, []);

        // Assert
        var nullNameRegions = (ImmutableArray<InteractiveRenderRegion>)rootAnalysisType.GetProperty("UncoveredRegions")!.GetValue(nullNameElementRoot)!;
        nullNameRegions.Should().ContainSingle();
        nullNameRegions[0].RootName.Should().Be(string.Empty);

        // Act
        var regularComponentRoot = createComponentRoot.Invoke(null, [null, errorBoundarySymbol, CancellationToken.None, Location.None])!;
        openComponent.Invoke(regularComponentRoot, [null, errorBoundarySymbol, Location.None]);
        closeNode.Invoke(regularComponentRoot, []);

        var ignoredComponentRoot = createComponentRoot.Invoke(null, [context.GetRequiredType("Microsoft.AspNetCore.Components.Web.PageTitle"), errorBoundarySymbol, CancellationToken.None, Location.None])!;
        openComponent.Invoke(ignoredComponentRoot, [null, errorBoundarySymbol, Location.None]);
        closeNode.Invoke(ignoredComponentRoot, []);

        // Assert
        ((bool)AnalyzerWhiteBoxTestHarness.InvokeAnalyzer("HasEventAttribute", shortErrorContentAttribute, context.SemanticModel, CancellationToken.None)!).Should().BeFalse();
        ((bool)AnalyzerWhiteBoxTestHarness.InvokeAnalyzer("HasAttributeNamed", shortErrorContentAttribute, context.SemanticModel, CancellationToken.None, "ErrorContent")!).Should().BeTrue();
        ((string?)AnalyzerWhiteBoxTestHarness.InvokeAnalyzer("TryGetAttributeName", foreignAttribute, context.SemanticModel, CancellationToken.None)).Should().BeNull();
        ((InteractiveRenderRegionKind?)AnalyzerWhiteBoxTestHarness.InvokeAnalyzer("TryGetComponentInteractiveRegionKind", intAttribute, context.SemanticModel, CancellationToken.None)).Should().BeNull();
        ((InteractiveRenderRegionKind?)AnalyzerWhiteBoxTestHarness.InvokeAnalyzer("TryGetComponentInteractiveRegionKind", genericEventCallbackAttribute, context.SemanticModel, CancellationToken.None)).Should().Be(InteractiveRenderRegionKind.ComponentCallback);
        ((bool)AnalyzerWhiteBoxTestHarness.InvokeAnalyzer(
            "IsBindingGeneratedComponentCallback",
            foreignAttribute,
            foreignAttribute.ArgumentList.Arguments[2].Expression,
            context.SemanticModel,
            CancellationToken.None)!).Should().BeFalse();

        ((bool)AnalyzerWhiteBoxTestHarness.InvokeAnalyzer(
            "BoundaryTypeHasBuiltInErrorContent",
            errorBoundarySymbol,
            CancellationToken.None)!).Should().BeFalse();
        ((bool)AnalyzerWhiteBoxTestHarness.InvokeAnalyzer(
            "BoundaryTypeHasBuiltInErrorContent",
            expressionBodyBoundary,
            CancellationToken.None)!).Should().BeFalse();
    }

    [Fact]
    public void GetBoundaryComponentNames_FindsDirectAndIndirectBoundariesInReferencedAssemblies()
    {
        // Arrange
        var baseLibrary = EmitLibrary("BaseLibrary", "namespace BaseLibrary; public class BaseBoundary : Microsoft.AspNetCore.Components.Web.ErrorBoundary { }", PlatformReferences.All);
        var derivedLibrary = EmitLibrary("DerivedLibrary", "namespace DerivedLibrary; public class IndirectBoundary : BaseLibrary.BaseBoundary { }", [.. PlatformReferences.All, baseLibrary]);
        var unrelatedLibrary = EmitLibrary("UnrelatedLibrary", "namespace UnrelatedLibrary; public class NotABoundary { }", PlatformReferences.All);
        var compilation = Microsoft.CodeAnalysis.CSharp.CSharpCompilation.Create(
            "Consumer",
            [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText("namespace Consumer; public class LocalBoundary : DerivedLibrary.IndirectBoundary { }", cancellationToken: TestContext.Current.CancellationToken)],
            [.. PlatformReferences.All, baseLibrary, derivedLibrary, unrelatedLibrary],
            new Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var errorBoundarySymbol = compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Components.Web.ErrorBoundary")!;

        // Act
        var names = (ImmutableHashSet<string>)AnalyzerWhiteBoxTestHarness.InvokeAnalyzer("GetBoundaryComponentNames", compilation, errorBoundarySymbol, CancellationToken.None)!;

        // Assert
        names.Order(StringComparer.Ordinal).Should().Equal(["BaseBoundary", "ErrorBoundary", "IndirectBoundary", "LocalBoundary"]);
    }

    private static InteractiveRenderRegionKind? GetInteractiveRegionKind(string statement)
    {
        var context = AnalyzerWhiteBoxTestHarness.CreateRenderTreeContext(statement);
        var invocation = context.FindInvocation("AddAttribute");
        return (InteractiveRenderRegionKind?)AnalyzerWhiteBoxTestHarness.InvokeAnalyzer(
            "TryGetComponentInteractiveRegionKind",
            invocation,
            context.SemanticModel,
            CancellationToken.None);
    }

    private static bool IsBindingCallback(string statement)
    {
        var context = AnalyzerWhiteBoxTestHarness.CreateRenderTreeContext(statement);
        var invocation = context.FindInvocation("AddAttribute");
        var valueExpression = invocation.ArgumentList.Arguments.Count > 2
            ? invocation.ArgumentList.Arguments[2].Expression
            : invocation;
        return (bool)AnalyzerWhiteBoxTestHarness.InvokeAnalyzer(
            "IsBindingGeneratedComponentCallback",
            invocation,
            valueExpression,
            context.SemanticModel,
            CancellationToken.None)!;
    }

    private static string? InvokeTryGetAttributeName(InvocationExpressionSyntax invocation, SemanticTestContext context) =>
        (string?)AnalyzerWhiteBoxTestHarness.InvokeAnalyzer(
            "TryGetAttributeName",
            invocation,
            context.SemanticModel,
            CancellationToken.None);

    private static string? InvokeTryGetElementName(InvocationExpressionSyntax invocation, SemanticTestContext context) =>
        (string?)AnalyzerWhiteBoxTestHarness.InvokeAnalyzer(
            "TryGetElementName",
            invocation,
            context.SemanticModel,
            CancellationToken.None);

    private static ITypeSymbol? InvokeGetValueExpressionType(ExpressionSyntax expression, SemanticTestContext context) =>
        (ITypeSymbol?)AnalyzerWhiteBoxTestHarness.InvokeAnalyzer(
            "GetValueExpressionType",
            expression,
            context.SemanticModel,
            CancellationToken.None);

    private static bool InvokeIsCreateBinderInvocation(InvocationExpressionSyntax invocation, SemanticTestContext context) =>
        (bool)AnalyzerWhiteBoxTestHarness.InvokeAnalyzer(
            "IsCreateBinderInvocation",
            invocation,
            context.SemanticModel,
            CancellationToken.None)!;

    private static MetadataReference EmitLibrary(string assemblyName, string source, IEnumerable<MetadataReference> references)
    {
        var compilation = Microsoft.CodeAnalysis.CSharp.CSharpCompilation.Create(
            assemblyName,
            [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(source)],
            references,
            new Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var stream = new MemoryStream();
        var result = compilation.Emit(stream);
        result.Success.Should().BeTrue(string.Join(Environment.NewLine, result.Diagnostics));
        return MetadataReference.CreateFromImage(stream.ToArray());
    }
}
