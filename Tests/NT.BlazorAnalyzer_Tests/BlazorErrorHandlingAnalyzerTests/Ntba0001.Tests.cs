using Microsoft.CodeAnalysis;
using NT.BlazorAnalyzer.Support;

namespace NT.BlazorAnalyzer.BlazorErrorHandlingAnalyzerTests;

public sealed class Ntba0001Tests
{
    [Fact]
    public async Task InteractiveDerivedErrorBoundaryWithBuiltInFallback_DoesNotReportNtba0001()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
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
                    """));

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0001");
    }

    [Fact]
    public async Task AbstractInteractiveBaseComponent_DoesNotReportNtba0001_WhenConcreteDerivedComponentsAreOwnedByWrappedParent()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            new SourceFile(
                Path: "Components/ClaimContactListCard.razor.g.cs",
                Text: """
                    namespace TestComponents
                    {
                        [TestComponents.ClaimContactListCard.__PrivateComponentRenderModeAttribute]
                        public abstract partial class ClaimContactListCard : global::Microsoft.AspNetCore.Components.ComponentBase
                        {
                            protected override void BuildRenderTree(global::Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder __builder)
                            {
                                __builder.OpenElement(0, "div");
                                __builder.CloseElement();
                            }

                            private sealed class __PrivateComponentRenderModeAttribute : global::Microsoft.AspNetCore.Components.RenderModeAttribute
                            {
                                public override global::Microsoft.AspNetCore.Components.IComponentRenderMode Mode =>
                                    global::Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveAuto;
                            }
                        }
                    }
                    """),
            new SourceFile(
                Path: "Components/WitnessContactsCard.cs",
                Text: """
                    namespace TestComponents;

                    public sealed class WitnessContactsCard : ClaimContactListCard
                    {
                    }
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "ManagementContacts",
                renderTreeStatements: """
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                    __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenComponent<global::TestComponents.WitnessContactsCard>(2);
                        __builder2.CloseComponent();
                    }));
                    __builder.AddAttribute(3, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
                    {
                        __builder3.OpenElement(4, "p");
                        __builder3.CloseElement();
                    }));
                    __builder.CloseComponent();
                    """));

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0001" && diagnostic.GetMessage().Contains("ClaimContactListCard", StringComparison.Ordinal));
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0001" && diagnostic.GetMessage().Contains("WitnessContactsCard", StringComparison.Ordinal));
    }

    [Fact]
    public async Task NonGenericOpenComponentBoundary_WithoutCallbacks_DoesNotReportNtba0001()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "NonGenericBoundaryComponent",
                renderTreeStatements: """
                    __builder.OpenComponent(0, typeof(global::Microsoft.AspNetCore.Components.Web.ErrorBoundary));
                    __builder.CloseComponent();
                    """));

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0001");
    }

    [Fact]
    public async Task MissingErrorBoundary_UsesRazorMarkupLocation_WhenRazorSourceIsAvailable()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            sources:
            [
                TestComponentSources.CreateInteractiveComponent(
                    componentName: "MarkupCounter",
                    renderTreeStatements: TestComponentSources.CreateButtonRenderTree("HandleClick"),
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
                    componentName: "MarkupCounter",
                    markup: """
                        @rendermode InteractiveServer
                        <button @onclick="HandleClick">Click</button>
                        """)
            ]);

        // Assert
        var diagnostic = diagnostics.Should().ContainSingle(static item => item.Id == "NTBA0001").Subject;
        diagnostic.Location.GetLineSpan().Path.Should().EndWithEquivalentOf("Components/MarkupCounter.razor");
    }

    [Fact]
    public async Task MissingErrorBoundary_ForComponentMethodGroupCallback_UsesRazorComponentLocation()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            sources:
            [
                TestComponentSources.CreateInteractiveComponent(
                    componentName: "EditPage",
                    renderTreeStatements: """
                        __builder.OpenComponent<global::TestComponents.EditorForm>(0);
                        __builder.AddAttribute(1, "OnSave", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create(this, HandleSave));
                        __builder.CloseComponent();
                        """,
                    razorMethods: """
                        private void HandleSave()
                        {
                            currentCount++;
                        }
                        """),
                TestComponentSources.CreateStaticComponent(
                    componentName: "EditorForm",
                    renderTreeStatements: """
                        __builder.OpenElement(0, "form");
                        __builder.CloseElement();
                        """)
            ],
            additionalFiles:
            [
                TestComponentSources.CreateRazorMarkup(
                    componentName: "EditPage",
                    markup: """
                        @rendermode InteractiveServer
                        <EditorForm OnSave="HandleSave" />
                        """)
            ]);

        // Assert
        var diagnostic = diagnostics.Should().ContainSingle(static item => item.Id == "NTBA0001").Subject;
        diagnostic.Location.GetLineSpan().Path.Should().EndWithEquivalentOf("Components/EditPage.razor");
        diagnostic.Location.GetLineSpan().StartLinePosition.Line.Should().Be(1);
    }

    [Fact]
    public async Task MissingErrorBoundary_UsesSyntheticRazorLocation_WhenOnlyGeneratedRazorExists()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "GeneratedOnlyCounter",
                renderTreeStatements: TestComponentSources.CreateButtonRenderTree("HandleClick"),
                razorMethods: """
                    private void HandleClick()
                    {
                        currentCount++;
                    }
                    """));

        // Assert
        var diagnostic = diagnostics.Should().ContainSingle(static item => item.Id == "NTBA0001").Subject;
        diagnostic.Location.GetLineSpan().Path.Should().EndWithEquivalentOf("Components/GeneratedOnlyCounter.razor.g.cs");
    }

    [Fact]
    public async Task SafeChildComponentBeforeBoundary_InRazorMarkup_DoesNotReportNtba0001()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            sources:
            [
                TestComponentSources.CreateInteractiveComponent(
                    componentName: "EditPage",
                    renderTreeStatements: """
                        __builder.OpenComponent<global::TestComponents.PageHeader>(0);
                        __builder.AddAttribute(1, "Title", "Header");
                        __builder.CloseComponent();
                        __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(2);
                        __builder.AddAttribute(3, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                        {
                            __builder2.OpenElement(4, "div");
                            __builder2.CloseElement();
                        }));
                        __builder.AddAttribute(5, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
                        {
                            __builder3.OpenElement(6, "p");
                            __builder3.CloseElement();
                        }));
                        __builder.CloseComponent();
                        """),
                TestComponentSources.CreateStaticComponent(
                    componentName: "PageHeader",
                    renderTreeStatements: """
                        __builder.OpenElement(0, "div");
                        __builder.CloseElement();
                        """)
            ],
            additionalFiles:
            [
                TestComponentSources.CreateRazorMarkup(
                    componentName: "EditPage",
                    markup: """
                        @rendermode InteractiveServer
                        <PageHeader Title="Header" />
                        <ErrorBoundary>
                            <div></div>
                            <ErrorContent>
                                <p>Error</p>
                            </ErrorContent>
                        </ErrorBoundary>
                        """)
            ]);

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0001");
    }

    [Fact]
    public async Task SafeChildComponentWithComputedParameterBeforeBoundary_InRazorMarkup_DoesNotReportNtba0001()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            sources:
            [
                TestComponentSources.CreateInteractiveComponent(
                    componentName: "EditPage",
                    renderTreeStatements: """
                        __builder.OpenComponent<global::TestComponents.PageHeader>(0);
                        __builder.AddAttribute(1, "Title", $"Edit {name}");
                        __builder.CloseComponent();
                        __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(2);
                        __builder.AddAttribute(3, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                        {
                            __builder2.OpenElement(4, "div");
                            __builder2.CloseElement();
                        }));
                        __builder.AddAttribute(5, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
                        {
                            __builder3.OpenElement(6, "p");
                            __builder3.CloseElement();
                        }));
                        __builder.CloseComponent();
                        """,
                    razorMethods: """
                        private string name = "Alice";
                        """),
                TestComponentSources.CreateStaticComponent(
                    componentName: "PageHeader",
                    renderTreeStatements: """
                        __builder.OpenElement(0, "div");
                        __builder.CloseElement();
                        """)
            ],
            additionalFiles:
            [
                TestComponentSources.CreateRazorMarkup(
                    componentName: "EditPage",
                    markup: """
                        @rendermode InteractiveServer
                        <PageHeader Title="@($"Edit {name}")" />
                        <ErrorBoundary>
                            <div></div>
                            <ErrorContent>
                                <p>Error</p>
                            </ErrorContent>
                        </ErrorBoundary>
                        """)
            ]);

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0001");
    }

    [Fact]
    public async Task InteractiveLayoutWithoutBoundary_DoesNotReportNtba0001()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "MainLayout",
                renderTreeStatements: """
                    __builder.OpenElement(0, "button");
                    __builder.AddAttribute(1, "onclick", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create<global::Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this, HandleClick));
                    __builder.CloseElement();
                    """,
                razorMethods: """
                    private void HandleClick()
                    {
                    }
                    """,
                baseType: "global::Microsoft.AspNetCore.Components.LayoutComponentBase"));

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0001");
    }

    [Fact]
    public async Task DerivedBoundaryRoot_WithProtectedConditionalContent_DoesNotReportNtba0001_ForOwnerOrInteractiveChild()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            sources:
            [
                TestComponentSources.CreateCustomBoundary("IntersectErrorBoundary"),
                TestComponentSources.CreateInteractiveComponent(
                    componentName: "PaginationButtonsWithCount",
                    renderTreeStatements: """
                        __builder.OpenElement(0, "div");
                        __builder.CloseElement();
                        """),
                new SourceFile(
                    Path: "Components/DashboardItem.cs",
                    Text: """
                        namespace TestComponents;

                        public abstract class DashboardItem : global::Microsoft.AspNetCore.Components.ComponentBase
                        {
                            protected static global::Microsoft.AspNetCore.Components.RenderFragment RenderTitle(string title) => __builder =>
                            {
                                __builder.OpenElement(0, "h3");
                                __builder.AddContent(1, title);
                                __builder.CloseElement();
                            };
                        }
                        """),
                new SourceFile(
                    Path: "Components/TnTDataGrid.razor.g.cs",
                    Text: """
                        namespace TestComponents
                        {
                            public partial class TnTDataGrid : global::Microsoft.AspNetCore.Components.ComponentBase
                            {
                                [global::Microsoft.AspNetCore.Components.Parameter]
                                public global::System.Func<int, int>? SortBy { get; set; }

                                protected override void BuildRenderTree(global::Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder __builder)
                                {
                                    __builder.OpenElement(0, "div");
                                    __builder.CloseElement();
                                }
                            }
                        }
                        """),
                TestComponentSources.CreateInteractiveComponent(
                    componentName: "UpcomingAndPastDueFollowUp",
                    baseType: "global::TestComponents.DashboardItem",
                    renderTreeStatements: """
                        __builder.OpenComponent<global::TestComponents.IntersectErrorBoundary>(0);
                        __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                        {
                            if (!RendererInfo.IsInteractive)
                            {
                                __builder2.OpenElement(2, "div");
                                __builder2.CloseElement();
                            }
                            else
                            {
                                __builder2.AddContent(3, RenderTitle("Upcoming and Past Due Follow-ups"));
                                __builder2.OpenComponent<global::TestComponents.TnTDataGrid>(4);
                                __builder2.AddAttribute(5, "SortBy", (global::System.Func<int, int>)(p => p));
                                __builder2.CloseComponent();
                                __builder2.OpenComponent<global::TestComponents.PaginationButtonsWithCount>(6);
                                __builder2.CloseComponent();
                            }
                        }));
                        __builder.CloseComponent();
                        """,
                    razorMethods: """
                        private RenderInfo RendererInfo { get; } = new RenderInfo();

                        private sealed class RenderInfo
                        {
                            public bool IsInteractive { get; } = true;
                        }
                        """)
            ],
            additionalFiles:
            [
                TestComponentSources.CreateRazorMarkup(
                    componentName: "UpcomingAndPastDueFollowUp",
                    markup: """
                        @rendermode InteractiveServer
                        @inherits DashboardItem

                        <TestComponents.IntersectErrorBoundary>
                            @if (!RendererInfo.IsInteractive) {
                                <div></div>
                            }
                            else {
                                @RenderTitle("Upcoming and Past Due Follow-ups")
                                <TnTDataGrid SortBy="@(p => p)" />
                                <PaginationButtonsWithCount />
                            }
                        </TestComponents.IntersectErrorBoundary>
                        """)
            ]);

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0001" && diagnostic.GetMessage().Contains("UpcomingAndPastDueFollowUp", StringComparison.Ordinal));
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0001" && diagnostic.GetMessage().Contains("PaginationButtonsWithCount", StringComparison.Ordinal));
    }

    [Fact]
    public async Task MissingErrorBoundary_ForInteractivePageRegionsNestedInsideInertHtmlRoot_ReportsNestedRegions()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            sources:
            [
                TestComponentSources.CreateStaticComponent(
                    componentName: "PageHeader",
                    renderTreeStatements: """
                        __builder.OpenElement(0, "h1");
                        __builder.CloseElement();
                        """),
                new SourceFile(
                    Path: "Components/TnTInputText.razor.g.cs",
                    Text: """
                        namespace TestComponents
                        {
                            public partial class TnTInputText : global::Microsoft.AspNetCore.Components.ComponentBase
                            {
                                [global::Microsoft.AspNetCore.Components.Parameter]
                                public string? Value { get; set; }

                                [global::Microsoft.AspNetCore.Components.Parameter]
                                public global::Microsoft.AspNetCore.Components.EventCallback<string?> ValueChanged { get; set; }

                                protected override void BuildRenderTree(global::Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder __builder)
                                {
                                    __builder.OpenElement(0, "input");
                                    __builder.CloseElement();
                                }
                            }
                        }
                        """),
                new SourceFile(
                    Path: "Components/TnTDataGrid.razor.g.cs",
                    Text: """
                        namespace TestComponents
                        {
                            public partial class TnTDataGrid : global::Microsoft.AspNetCore.Components.ComponentBase
                            {
                                [global::Microsoft.AspNetCore.Components.Parameter]
                                public global::Microsoft.AspNetCore.Components.EventCallback<string> OnRowClicked { get; set; }

                                protected override void BuildRenderTree(global::Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder __builder)
                                {
                                    __builder.OpenElement(0, "table");
                                    __builder.CloseElement();
                                }
                            }
                        }
                        """),
                TestComponentSources.CreateInteractiveComponent(
                    componentName: "Roles",
                    renderTreeStatements: """
                        __builder.OpenComponent<global::TestComponents.PageHeader>(0);
                        __builder.AddComponentParameter(1, "Title", global::Microsoft.AspNetCore.Components.CompilerServices.RuntimeHelpers.TypeCheck<string>("Roles"));
                        __builder.AddComponentParameter(2, "SetPageTitle", global::Microsoft.AspNetCore.Components.CompilerServices.RuntimeHelpers.TypeCheck<bool>(true));
                        __builder.CloseComponent();

                        __builder.OpenElement(3, "div");
                        __builder.OpenElement(4, "div");
                        __builder.OpenComponent<global::TestComponents.TnTInputText>(5);
                        __builder.AddComponentParameter(6, "Value", global::Microsoft.AspNetCore.Components.CompilerServices.RuntimeHelpers.TypeCheck<string?>(_filter));
                        __builder.AddComponentParameter(7, "ValueChanged", global::Microsoft.AspNetCore.Components.CompilerServices.RuntimeHelpers.TypeCheck<global::Microsoft.AspNetCore.Components.EventCallback<string?>>(global::Microsoft.AspNetCore.Components.EventCallback.Factory.CreateBinder<string?>(this, __value => _filter = __value, _filter)));
                        __builder.CloseComponent();
                        __builder.CloseElement();

                        __builder.OpenComponent<global::TestComponents.TnTDataGrid>(8);
                        __builder.AddComponentParameter(9, "OnRowClicked", global::Microsoft.AspNetCore.Components.CompilerServices.RuntimeHelpers.TypeCheck<global::Microsoft.AspNetCore.Components.EventCallback<string>>(global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create<string>(this, value => OpenRole(value))));
                        __builder.CloseComponent();
                        __builder.CloseElement();
                        """,
                    razorMethods: """
                        private string? _filter;

                        private void OpenRole(string role)
                        {
                        }
                        """)
            ],
            additionalFiles:
            [
                TestComponentSources.CreateRazorMarkup(
                    componentName: "Roles",
                    markup: """
                        @rendermode InteractiveServer

                        <PageHeader Title="Roles" />

                        <div class="roles">
                            <div class="filters">
                                <TnTInputText @bind-Value="_filter" />
                            </div>

                            <TnTDataGrid OnRowClicked="@((string value) => OpenRole(value))" />
                        </div>
                        """)
            ]);

        // Assert
        var ntba0001Diagnostics = diagnostics.Where(static diagnostic => diagnostic.Id == "NTBA0001").ToArray();

        ntba0001Diagnostics.Should().SatisfyRespectively(
            diagnostic => diagnostic.GetMessage().Should().Contain("TnTInputText"),
            diagnostic => diagnostic.GetMessage().Should().Contain("TnTDataGrid"));
    }

    [Fact]
    public async Task InteractiveComponent_WithOnlyIgnoredHeadContentAndStaticMarkup_DoesNotReportNtba0001()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Forbidden",
                renderTreeStatements: """
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.PageTitle>(0);
                    __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.AddContent(2, "Forbidden");
                    }));
                    __builder.CloseComponent();
                    __builder.OpenElement(3, "h1");
                    __builder.AddContent(4, "Forbidden");
                    __builder.CloseElement();
                    __builder.OpenElement(5, "p");
                    __builder.AddContent(6, "Static content");
                    __builder.CloseElement();
                    """));

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0001");
    }

    [Fact]
    public async Task InteractiveParent_DoesNotReportNtba0001_ForStaticLeafChildWithOnlyIgnoredHeadContentAndMarkup()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Page",
                renderTreeStatements: """
                    __builder.OpenComponent<global::TestComponents.PageHeader>(0);
                    __builder.CloseComponent();
                    """),
            TestComponentSources.CreateStaticComponent(
                componentName: "PageHeader",
                renderTreeStatements: """
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.PageTitle>(0);
                    __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.AddContent(2, "Header");
                    }));
                    __builder.CloseComponent();
                    __builder.OpenElement(3, "div");
                    __builder.OpenElement(4, "h3");
                    __builder.AddContent(5, "Header");
                    __builder.CloseElement();
                    __builder.CloseElement();
                    """));

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0001");
    }

    [Fact]
    public async Task InteractiveComponent_WithSafeChildComponentBeforeBoundary_DoesNotReportNtba0001()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Page",
                renderTreeStatements: """
                    __builder.OpenComponent<global::TestComponents.PageHeader>(0);
                    __builder.AddAttribute(1, "Title", "Header");
                    __builder.CloseComponent();
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(2);
                    __builder.AddAttribute(3, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenElement(4, "div");
                        __builder2.CloseElement();
                    }));
                    __builder.AddAttribute(5, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
                    {
                        __builder3.OpenElement(6, "p");
                        __builder3.CloseElement();
                    }));
                    __builder.CloseComponent();
                    """),
            TestComponentSources.CreateStaticComponent(
                componentName: "PageHeader",
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.CloseElement();
                    """));

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0001");
    }

    [Fact]
    public async Task InteractiveComponent_WithChildComponentCallbackBeforeBoundary_ReportsNtba0001()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Page",
                renderTreeStatements: """
                    __builder.OpenComponent<global::TestComponents.CallbackChild>(0);
                    __builder.AddAttribute(1, "OnSave", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create(this, HandleSave));
                    __builder.CloseComponent();
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(2);
                    __builder.AddAttribute(3, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenElement(4, "div");
                        __builder2.CloseElement();
                    }));
                    __builder.AddAttribute(5, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
                    {
                        __builder3.OpenElement(6, "p");
                        __builder3.CloseElement();
                    }));
                    __builder.CloseComponent();
                    """,
                razorMethods: """
                    private void HandleSave()
                    {
                        currentCount++;
                    }
                    """),
            TestComponentSources.CreateStaticComponent(
                componentName: "CallbackChild",
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.CloseElement();
                    """));

        // Assert
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0001" && diagnostic.GetMessage().Contains("component 'Page'", StringComparison.Ordinal));
    }

    [Fact]
    public async Task InteractiveComponent_WithChildComponentRenderFragmentOnlyBeforeBoundary_DoesNotReportNtba0001()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Page",
                renderTreeStatements: """
                    __builder.OpenComponent<global::TestComponents.TemplateChild>(0);
                    __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenElement(2, "span");
                        __builder2.CloseElement();
                    }));
                    __builder.CloseComponent();
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(3);
                    __builder.AddAttribute(4, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenElement(5, "div");
                        __builder2.CloseElement();
                    }));
                    __builder.AddAttribute(6, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
                    {
                        __builder3.OpenElement(7, "p");
                        __builder3.CloseElement();
                    }));
                    __builder.CloseComponent();
                    """),
            TestComponentSources.CreateStaticComponent(
                componentName: "TemplateChild",
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.CloseElement();
                    """));

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0001");
    }

    [Fact]
    public async Task InteractiveComponent_WithChildComponentBindingCallbackBeforeBoundary_ReportsNtba0001()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Page",
                renderTreeStatements: """
                    __builder.OpenComponent<global::TestComponents.BindChild>(0);
                    __builder.AddAttribute(1, "Value", currentValue);
                    __builder.AddAttribute(2, "ValueChanged", global::Microsoft.AspNetCore.Components.EventCallback.Factory.CreateBinder<string>(this, __value => currentValue = __value, currentValue));
                    __builder.CloseComponent();
                    """,
                razorMethods: """
                    private string currentValue = string.Empty;
                    """),
            TestComponentSources.CreateStaticComponent(
                componentName: "BindChild",
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.CloseElement();
                    """));

        // Assert
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0001" && diagnostic.GetMessage().Contains("component 'Page'", StringComparison.Ordinal));
    }

    [Fact]
    public async Task InteractiveComponent_WithDelegateAndAnonymousComponentCallbacksBeforeBoundary_ReportsMultipleNtba0001Diagnostics()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Page",
                renderTreeStatements: """
                    __builder.OpenComponent<global::TestComponents.DelegateChild>(0);
                    __builder.AddAttribute(1, "Changed", (global::System.Action)(() => HandleLambda()));
                    __builder.CloseComponent();
                    __builder.OpenComponent<global::TestComponents.AnonymousChild>(2);
                    __builder.AddAttribute(3, "Changed", (global::System.Action)delegate { HandleAnonymous(); });
                    __builder.CloseComponent();
                    """,
                razorMethods: """
                    private void HandleLambda()
                    {
                        currentCount++;
                    }

                    private void HandleAnonymous()
                    {
                        currentCount++;
                    }
                    """),
            TestComponentSources.CreateStaticComponent(
                componentName: "DelegateChild",
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.CloseElement();
                    """),
            TestComponentSources.CreateStaticComponent(
                componentName: "AnonymousChild",
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.CloseElement();
                    """));

        // Assert
        diagnostics.Count(diagnostic => diagnostic.Id == "NTBA0001").Should().Be(2);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BuildRenderTreeOverload_DoesNotReplaceTheRenderedRegions(bool overloadFirst)
    {
        // Arrange
        const string overload = "protected void BuildRenderTree(global::Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder __builder, int unused) { }";
        var methods = overloadFirst
            ? overload + "\nprivate void HandleClick() { }"
            : "private void HandleClick() { }\n" + overload;

        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            [TestComponentSources.CreateInteractiveComponent(componentName: "Counter", renderTreeStatements: TestComponentSources.ButtonRenderTree, razorMethods: methods)],
            concurrentAnalysis: false);

        // Assert
        diagnostics.Should().Contain(static diagnostic => diagnostic.Id == "NTBA0001");
    }

    [Fact]
    public async Task FunctionPointerCall_DoesNotCrashTheAnalyzer()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Pointer",
                renderTreeStatements: TestComponentSources.ButtonRenderTree,
                razorMethods: """
                    private unsafe void HandleClick()
                    {
                        delegate*<void> callback = &Noop;
                        callback();
                    }

                    private static void Noop()
                    {
                    }
                    """));

        // Assert
        // The harness fails on any AD0001; reaching the rule check proves the analyzer completed.
        diagnostics.Should().Contain(static diagnostic => diagnostic.Id == "NTBA0001");
    }
}
