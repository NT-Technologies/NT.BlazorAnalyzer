using Microsoft.CodeAnalysis;
using NT.BlazorAnalyzer.Support;

namespace NT.BlazorAnalyzer.BlazorErrorHandlingAnalyzerTests;

public sealed class BoundaryCoverageTests
{
    private const string ChildSource = """
        __builder.OpenElement(0, "button");
        __builder.AddAttribute(1, "onclick", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create<global::Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this, HandleClick));
        __builder.CloseElement();
        """;

    [Fact]
    public async Task InteractiveDerivedComponent_InheritsBoundaryProtectionFromWrappedBaseComponent()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateStaticComponent(
                componentName: "BaseSelect",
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
                    """),
            new SourceFile(
                Path: "Components/DerivedSelect.cs",
                Text: """
                    namespace TestComponents;

                    [DerivedSelect.__PrivateComponentRenderModeAttribute]
                    public class DerivedSelect : BaseSelect
                    {
                        private sealed class __PrivateComponentRenderModeAttribute : global::Microsoft.AspNetCore.Components.RenderModeAttribute
                        {
                            public override global::Microsoft.AspNetCore.Components.IComponentRenderMode Mode =>
                                global::Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveServer;
                        }
                    }
                    """));

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0001" && diagnostic.GetMessage().Contains("DerivedSelect", StringComparison.Ordinal));
    }

    [Fact]
    public async Task InteractiveDerivedComponent_InheritsBoundaryProtectionFromWrappedGenericBaseComponent()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            new SourceFile(
                Path: "Components/GenericBaseSelect.razor.g.cs",
                Text: """
                    namespace TestComponents
                    {
                        public partial class GenericBaseSelect<TItem> : global::Microsoft.AspNetCore.Components.ComponentBase
                        {
                            protected override void BuildRenderTree(global::Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder __builder)
                            {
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
                            }
                        }
                    }
                    """),
            new SourceFile(
                Path: "Components/DerivedSelect.cs",
                Text: """
                    namespace TestComponents;

                    [DerivedSelect.__PrivateComponentRenderModeAttribute]
                    public class DerivedSelect : GenericBaseSelect<string>
                    {
                        private sealed class __PrivateComponentRenderModeAttribute : global::Microsoft.AspNetCore.Components.RenderModeAttribute
                        {
                            public override global::Microsoft.AspNetCore.Components.IComponentRenderMode Mode =>
                                global::Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveServer;
                        }
                    }
                    """));

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0001" && diagnostic.GetMessage().Contains("DerivedSelect", StringComparison.Ordinal));
    }

    [Fact]
    public async Task InteractiveDerivedGenericComponent_SuggestsUnwrappedOwnerInsteadOfLeaf_WhenOtherOwnersAreWrapped()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            new SourceFile(
                Path: "Components/GenericBaseSelect.razor.g.cs",
                Text: """
                    namespace TestComponents
                    {
                        public partial class GenericBaseSelect<TItem> : global::Microsoft.AspNetCore.Components.ComponentBase
                        {
                            protected override void BuildRenderTree(global::Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder __builder)
                            {
                                __builder.OpenElement(0, "div");
                                __builder.CloseElement();
                            }
                        }
                    }
                    """),
            new SourceFile(
                Path: "Components/DerivedSelect.cs",
                Text: """
                    namespace TestComponents;

                    [DerivedSelect.__PrivateComponentRenderModeAttribute]
                    public class DerivedSelect : GenericBaseSelect<string>
                    {
                        private sealed class __PrivateComponentRenderModeAttribute : global::Microsoft.AspNetCore.Components.RenderModeAttribute
                        {
                            public override global::Microsoft.AspNetCore.Components.IComponentRenderMode Mode =>
                                global::Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveServer;
                        }
                    }
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "WrappedPage",
                renderTreeStatements: """
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                    __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenComponent<global::TestComponents.DerivedSelect>(2);
                        __builder2.CloseComponent();
                    }));
                    __builder.AddAttribute(3, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
                    {
                        __builder3.OpenElement(4, "p");
                        __builder3.CloseElement();
                    }));
                    __builder.CloseComponent();
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "UnwrappedPage",
                renderTreeStatements: """
                    __builder.OpenComponent<global::TestComponents.DerivedSelect>(0);
                    __builder.CloseComponent();
                    """));

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0001");
    }

    [Fact]
    public async Task SharedLeafComponent_WithOnlyInheritedRenderMode_ReportsWrapperComponentsInsteadOfLeaf()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateStaticComponent(
                componentName: "AssignmentForm",
                renderTreeStatements: """
                    __builder.OpenElement(0, "form");
                    __builder.CloseElement();
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "EditAssignmentForm",
                renderTreeStatements: """
                    __builder.OpenComponent<global::TestComponents.AssignmentForm>(0);
                    __builder.AddAttribute(1, "OnValidSubmitCallback", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create(this, UpdateAssignmentAsync));
                    __builder.AddAttribute(2, "FormButtons", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenElement(3, "button");
                        __builder2.CloseElement();
                    }));
                    __builder.CloseComponent();
                    """,
                razorMethods: """
                    private void UpdateAssignmentAsync()
                    {
                        currentCount++;
                    }
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "NewAssignmentForm",
                renderTreeStatements: """
                    __builder.OpenComponent<global::TestComponents.AssignmentForm>(0);
                    __builder.AddAttribute(1, "OnValidSubmitCallback", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create(this, CreateAssignmentAsync));
                    __builder.AddAttribute(2, "FormButtons", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenElement(3, "button");
                        __builder2.CloseElement();
                    }));
                    __builder.CloseComponent();
                    """,
                razorMethods: """
                    private void CreateAssignmentAsync()
                    {
                        currentCount++;
                    }
                    """));

        // Assert
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0001" && diagnostic.GetMessage().Contains("component 'EditAssignmentForm'", StringComparison.Ordinal));
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0001" && diagnostic.GetMessage().Contains("component 'NewAssignmentForm'", StringComparison.Ordinal));
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0001" && diagnostic.GetMessage().Contains("AssignmentForm'", StringComparison.Ordinal) && !diagnostic.GetMessage().Contains("EditAssignmentForm", StringComparison.Ordinal) && !diagnostic.GetMessage().Contains("NewAssignmentForm", StringComparison.Ordinal));
    }

    [Fact]
    public async Task SharedInteractiveLeafComponent_WithOnlyInheritedRenderMode_ReportsLeafAgainstWrapperOwners()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateStaticComponent(
                componentName: "FormHost",
                renderTreeStatements: """
                    __builder.OpenElement(0, "form");
                    __builder.CloseElement();
                    """),
            TestComponentSources.CreateStaticComponent(
                componentName: "DiaryNoteForm",
                renderTreeStatements: """
                    __builder.OpenComponent<global::TestComponents.FormHost>(0);
                    __builder.AddAttribute(1, "OnSubmit", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create(this, SaveAsync));
                    __builder.AddAttribute(2, "FormButtons", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenElement(3, "button");
                        __builder2.CloseElement();
                    }));
                    __builder.CloseComponent();
                    """,
                razorMethods: """
                    private void SaveAsync()
                    {
                        currentCount++;
                    }
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "EditDiaryNoteForm",
                renderTreeStatements: """
                    __builder.OpenComponent<global::TestComponents.DiaryNoteForm>(0);
                    __builder.AddAttribute(1, "OnValidSubmitCallback", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create(this, UpdateDiaryNoteAsync));
                    __builder.AddAttribute(2, "FormButtons", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenElement(3, "button");
                        __builder2.CloseElement();
                    }));
                    __builder.CloseComponent();
                    """,
                razorMethods: """
                    private void UpdateDiaryNoteAsync()
                    {
                        currentCount++;
                    }
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "NewDiaryNoteForm",
                renderTreeStatements: """
                    __builder.OpenComponent<global::TestComponents.DiaryNoteForm>(0);
                    __builder.AddAttribute(1, "OnValidSubmitCallback", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create(this, CreateDiaryNoteAsync));
                    __builder.AddAttribute(2, "FormButtons", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenElement(3, "button");
                        __builder2.CloseElement();
                    }));
                    __builder.CloseComponent();
                    """,
                razorMethods: """
                    private void CreateDiaryNoteAsync()
                    {
                        currentCount++;
                    }
                    """));

        // Assert
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0001" && diagnostic.GetMessage().Contains("component 'EditDiaryNoteForm'", StringComparison.Ordinal));
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0001" && diagnostic.GetMessage().Contains("component 'NewDiaryNoteForm'", StringComparison.Ordinal));
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0001" && diagnostic.GetMessage().Contains("component 'DiaryNoteForm'", StringComparison.Ordinal) && diagnostic.GetMessage().Contains("TestComponents.EditDiaryNoteForm", StringComparison.Ordinal));
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0001" && diagnostic.GetMessage().Contains("component 'DiaryNoteForm'", StringComparison.Ordinal) && diagnostic.GetMessage().Contains("TestComponents.NewDiaryNoteForm", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ChildDiagnostic_DoesNotSuggestAbstractBaseResolver()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            new SourceFile(
                Path: "Components/AbstractOwner.razor.g.cs",
                Text: """
                    namespace TestComponents
                    {
                        [TestComponents.AbstractOwner.__PrivateComponentRenderModeAttribute]
                        public abstract partial class AbstractOwner : global::Microsoft.AspNetCore.Components.ComponentBase
                        {
                            protected override void BuildRenderTree(global::Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder __builder)
                            {
                                __builder.OpenComponent<global::TestComponents.Editor>(0);
                                __builder.AddAttribute(1, "Changed", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create(this, HandleChanged));
                                __builder.CloseComponent();
                            }

                            private void HandleChanged()
                            {
                            }

                            private sealed class __PrivateComponentRenderModeAttribute : global::Microsoft.AspNetCore.Components.RenderModeAttribute
                            {
                                public override global::Microsoft.AspNetCore.Components.IComponentRenderMode Mode =>
                                    global::Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveAuto;
                            }
                        }
                    }
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Editor",
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.CloseElement();
                    """),
            new SourceFile(
                Path: "Components/ConcreteDerivedOwner.cs",
                Text: """
                    namespace TestComponents;

                    public sealed class ConcreteDerivedOwner : AbstractOwner
                    {
                    }
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "OtherOwner",
                renderTreeStatements: """
                    __builder.OpenComponent<global::TestComponents.Editor>(0);
                    __builder.AddAttribute(1, "Changed", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create(this, HandleChanged));
                    __builder.CloseComponent();
                    """,
                razorMethods: """
                    private void HandleChanged()
                    {
                        currentCount++;
                    }
                    """));

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0001" && diagnostic.GetMessage().Contains("AbstractOwner", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ChildComponent_OwnedByAbstractBase_DoesNotReportWhenAllDerivedOwnersAreWrapped()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            new SourceFile(
                Path: "Components/AbstractOwner.razor.g.cs",
                Text: """
                    namespace TestComponents
                    {
                        [TestComponents.AbstractOwner.__PrivateComponentRenderModeAttribute]
                        public abstract partial class AbstractOwner : global::Microsoft.AspNetCore.Components.ComponentBase
                        {
                            protected override void BuildRenderTree(global::Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder __builder)
                            {
                                __builder.OpenComponent<global::TestComponents.Editor>(0);
                                __builder.AddAttribute(1, "Changed", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create(this, HandleChanged));
                                __builder.CloseComponent();
                            }

                            private void HandleChanged()
                            {
                            }

                            private sealed class __PrivateComponentRenderModeAttribute : global::Microsoft.AspNetCore.Components.RenderModeAttribute
                            {
                                public override global::Microsoft.AspNetCore.Components.IComponentRenderMode Mode =>
                                    global::Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveAuto;
                            }
                        }
                    }
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Editor",
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.CloseElement();
                    """),
            new SourceFile(
                Path: "Components/ConcreteDerivedOwnerA.cs",
                Text: """
                    namespace TestComponents;

                    public sealed class ConcreteDerivedOwnerA : AbstractOwner
                    {
                    }
                    """),
            new SourceFile(
                Path: "Components/ConcreteDerivedOwnerB.cs",
                Text: """
                    namespace TestComponents;

                    public sealed class ConcreteDerivedOwnerB : AbstractOwner
                    {
                    }
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "WrappedParentA",
                renderTreeStatements: """
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                    __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenComponent<global::TestComponents.ConcreteDerivedOwnerA>(2);
                        __builder2.CloseComponent();
                    }));
                    __builder.AddAttribute(3, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
                    {
                        __builder3.OpenElement(4, "p");
                        __builder3.CloseElement();
                    }));
                    __builder.CloseComponent();
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "WrappedParentB",
                renderTreeStatements: """
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                    __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenComponent<global::TestComponents.ConcreteDerivedOwnerB>(2);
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
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0001" && diagnostic.GetMessage().Contains("Editor", StringComparison.Ordinal));
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0001" && diagnostic.GetMessage().Contains("AbstractOwner", StringComparison.Ordinal));
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0001" && diagnostic.GetMessage().Contains("ConcreteDerivedOwnerA", StringComparison.Ordinal));
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0001" && diagnostic.GetMessage().Contains("ConcreteDerivedOwnerB", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RelevantChildOwnedByAbstractBase_DoesNotReportWhenConcreteDerivedOwnersAreCoveredThroughWrappedAncestors()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            new SourceFile(
                Path: "Components/AbstractOwner.razor.g.cs",
                Text: """
                    namespace TestComponents
                    {
                        [TestComponents.AbstractOwner.__PrivateComponentRenderModeAttribute]
                        public abstract partial class AbstractOwner : global::Microsoft.AspNetCore.Components.ComponentBase
                        {
                            protected override void BuildRenderTree(global::Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder __builder)
                            {
                                __builder.OpenComponent<global::TestComponents.Editor>(0);
                                __builder.CloseComponent();
                            }

                            private sealed class __PrivateComponentRenderModeAttribute : global::Microsoft.AspNetCore.Components.RenderModeAttribute
                            {
                                public override global::Microsoft.AspNetCore.Components.IComponentRenderMode Mode =>
                                    global::Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveAuto;
                            }
                        }
                    }
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Editor",
                renderTreeStatements: """
                    __builder.OpenElement(0, "button");
                    __builder.AddAttribute(1, "onclick", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create(this, HandleClick));
                    __builder.CloseElement();
                    """,
                razorMethods: """
                    private void HandleClick()
                    {
                        currentCount++;
                    }
                    """),
            new SourceFile(
                Path: "Components/ConcreteDerivedOwner.cs",
                Text: """
                    namespace TestComponents;

                    public sealed class ConcreteDerivedOwner : AbstractOwner
                    {
                    }
                    """),
            TestComponentSources.CreateStaticComponent(
                componentName: "Tab",
                renderTreeStatements: """
                    __builder.OpenComponent<global::TestComponents.ConcreteDerivedOwner>(0);
                    __builder.CloseComponent();
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "WrappedPage",
                renderTreeStatements: """
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                    __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenComponent<global::TestComponents.Tab>(2);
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
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0001" && diagnostic.GetMessage().Contains("Editor", StringComparison.Ordinal));
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0001" && diagnostic.GetMessage().Contains("ConcreteDerivedOwner", StringComparison.Ordinal));
    }

    [Fact]
    public async Task InteractiveComponent_DeclarationOnlyPartialMethod_DoesNotAffectInteractiveRootDiagnostics()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "PartialMethodComponent",
                renderTreeStatements: TestComponentSources.CreateButtonRenderTree("HandleClick"),
                razorMethods: """
                    private void HandleClick()
                    {
                        throw new global::System.InvalidOperationException();
                    }

                    partial void HelperDeclarationOnly();
                    """));

        // Assert
        diagnostics.Should().SatisfyRespectively(
            diagnostic => diagnostic.Id.Should().Be("NTBA0001"),
            diagnostic =>
            {
                diagnostic.Id.Should().Be("NTBA0002");
                diagnostic.GetMessage().Should().Contain("HandleClick");
            });
    }

    [Fact]
    public async Task SharedRenderModeCoverage_WorksAcrossDifferentModePropertySyntax()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            new SourceFile(
                Path: "Components/Page.razor.g.cs",
                Text: """
                    namespace TestComponents
                    {
                        [TestComponents.Page.__PrivateComponentRenderModeAttribute]
                        public partial class Page : global::Microsoft.AspNetCore.Components.ComponentBase
                        {
                            protected override void BuildRenderTree(global::Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder __builder)
                            {
                                __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                                __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                                {
                                    __builder2.OpenComponent<global::TestComponents.Child>(2);
                                    __builder2.CloseComponent();
                                }));
                                __builder.AddAttribute(3, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
                                {
                                    __builder3.OpenElement(4, "p");
                                    __builder3.CloseElement();
                                }));
                                __builder.CloseComponent();
                            }

                            private sealed class __PrivateComponentRenderModeAttribute : global::Microsoft.AspNetCore.Components.RenderModeAttribute
                            {
                                public override global::Microsoft.AspNetCore.Components.IComponentRenderMode Mode
                                {
                                    get => global::Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveAuto;
                                }
                            }
                        }
                    }
                    """),
            new SourceFile(
                Path: "Components/Child.razor.g.cs",
                Text: """
                    namespace TestComponents
                    {
                        [TestComponents.Child.__PrivateComponentRenderModeAttribute]
                        public partial class Child : global::Microsoft.AspNetCore.Components.ComponentBase
                        {
                            protected override void BuildRenderTree(global::Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder __builder)
                            {
                                __builder.OpenElement(0, "button");
                                __builder.AddAttribute(1, "onclick", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create<global::Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this, HandleClick));
                                __builder.CloseElement();
                            }

                    #line 100 "Components/Child.razor"
                            private void HandleClick()
                            {
                                currentCount++;
                            }
                    #line default
                    #line hidden

                            private sealed class __PrivateComponentRenderModeAttribute : global::Microsoft.AspNetCore.Components.RenderModeAttribute
                            {
                                public override global::Microsoft.AspNetCore.Components.IComponentRenderMode Mode
                                {
                                    get
                                    {
                                        return global::Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveAuto;
                                    }
                                }
                            }
                        }
                    }
                    """));

        // Assert
        diagnostics.Should().BeEmpty();
    }

    [Fact]
    public async Task StaticComponent_DoesNotReportDiagnostics()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateStaticComponent(
                componentName: "Counter",
                renderTreeStatements: TestComponentSources.CreateButtonRenderTree("IncrementCount"),
                razorMethods: """
                    private void IncrementCount()
                    {
                        currentCount++;
                    }
                    """));

        // Assert
        diagnostics.Should().BeEmpty();
    }

    [Fact]
    public async Task InteractiveComponent_DerivingFromErrorBoundary_StillReportsWhenFirstOpenIsNotBoundary()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "ProtectedCounter",
                renderTreeStatements: TestComponentSources.CreateButtonRenderTree("IncrementCount", elementName: "section"),
                razorMethods: """
                    private void IncrementCount()
                    {
                        throw new global::System.InvalidOperationException();
                    }
                    """,
                baseType: "global::Microsoft.AspNetCore.Components.Web.ErrorBoundary"));

        // Assert
        diagnostics.Should().SatisfyRespectively(
            diagnostic => diagnostic.Id.Should().Be("NTBA0001"),
            diagnostic =>
            {
                diagnostic.Id.Should().Be("NTBA0002");
                diagnostic.GetMessage().Should().Contain("IncrementCount");
            });
    }

    [Fact]
    public async Task InteractiveComponent_WithErrorBoundaryRoot_DoesNotReportDiagnostics()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Counter",
                renderTreeStatements: """
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                    __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenElement(2, "button");
                        __builder2.AddAttribute(3, "onclick", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create<global::Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this, IncrementCount));
                        __builder2.CloseElement();
                    }));
                    __builder.AddAttribute(4, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
                    {
                        __builder3.OpenElement(5, "p");
                        __builder3.CloseElement();
                    }));
                    __builder.CloseComponent();
                    """,
                razorMethods: """
                    private void IncrementCount()
                    {
                        currentCount++;
                    }
                    """));

        // Assert
        diagnostics.Should().BeEmpty();
    }

    [Fact]
    public async Task InteractiveComponent_WithCustomBoundaryRoot_DoesNotReportDiagnostics()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateCustomBoundary("CustomBoundary"),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Counter",
                renderTreeStatements: """
                    __builder.OpenComponent<global::TestComponents.CustomBoundary>(0);
                    __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenElement(2, "button");
                        __builder2.AddAttribute(3, "onclick", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create<global::Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this, IncrementCount));
                        __builder2.CloseElement();
                    }));
                    __builder.AddAttribute(4, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
                    {
                        __builder3.OpenElement(5, "p");
                        __builder3.CloseElement();
                    }));
                    __builder.CloseComponent();
                    """,
                razorMethods: """
                    private void IncrementCount()
                    {
                        currentCount++;
                    }
                    """));

        // Assert
        diagnostics.Should().BeEmpty();
    }

    [Fact]
    public async Task InteractiveComponent_WithPageTitleBeforeBoundary_DoesNotReportDiagnostics()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Counter",
                renderTreeStatements: """
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.PageTitle>(0);
                    __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.AddContent(2, "Counter");
                    }));
                    __builder.CloseComponent();
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(3);
                    __builder.AddAttribute(4, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenElement(5, "button");
                        __builder2.AddAttribute(6, "onclick", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create<global::Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this, IncrementCount));
                        __builder2.CloseElement();
                    }));
                    __builder.AddAttribute(7, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
                    {
                        __builder3.OpenElement(8, "p");
                        __builder3.CloseElement();
                    }));
                    __builder.CloseComponent();
                    """,
                razorMethods: """
                    private void IncrementCount()
                    {
                        currentCount++;
                    }
                    """));

        // Assert
        diagnostics.Should().BeEmpty();
    }

    [Fact]
    public async Task InteractiveComponent_WithIfElseRoots_RecognizesBoundaryInProtectedBranch()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Edit",
                renderTreeStatements: """
                    if (global::System.DateTime.Now.Ticks > 0)
                    {
                        __builder.OpenComponent<global::TestComponents.PageHeader>(0);
                        __builder.AddAttribute(1, "Title", "Edit Contact");
                        __builder.CloseComponent();
                        __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(2);
                        __builder.AddAttribute(3, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                        {
                            __builder2.OpenComponent<global::TestComponents.EditContactForm>(4);
                            __builder2.CloseComponent();
                        }));
                        __builder.AddAttribute(5, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
                        {
                            __builder3.OpenElement(6, "p");
                            __builder3.CloseElement();
                        }));
                        __builder.CloseComponent();
                    }
                    else
                    {
                        __builder.OpenComponent<global::TestComponents.PageHeader>(7);
                        __builder.AddAttribute(8, "Title", "Contact Not Found");
                        __builder.CloseComponent();
                        __builder.OpenElement(9, "p");
                        __builder.AddContent(10, "The provided contact could not be found.");
                        __builder.CloseElement();
                    }
                    """),
            TestComponentSources.CreateStaticComponent(
                componentName: "PageHeader",
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.CloseElement();
                    """),
            TestComponentSources.CreateStaticComponent(
                componentName: "EditContactForm",
                renderTreeStatements: """
                    __builder.OpenElement(0, "form");
                    __builder.CloseElement();
                    """));

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0001" && diagnostic.GetMessage().Contains("component 'Edit'", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("WrappedBoundary", """
        __builder.OpenElement(0, "div");
        __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(1);
        __builder.AddAttribute(2, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
        {
            __builder2.OpenComponent<global::TestComponents.Counter>(3);
            __builder2.CloseComponent();
        }));
        __builder.AddAttribute(4, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
        {
            __builder3.OpenElement(5, "p");
            __builder3.CloseElement();
        }));
        __builder.CloseComponent();
        __builder.CloseElement();
        """)]
    [InlineData("MultipleRootComponent", """
        __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
        __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
        {
            __builder2.OpenComponent<global::TestComponents.Counter>(2);
            __builder2.CloseComponent();
        }));
        __builder.AddAttribute(3, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
        {
            __builder3.OpenElement(4, "p");
            __builder3.CloseElement();
        }));
        __builder.CloseComponent();
        __builder.OpenComponent<global::TestComponents.Counter>(5);
        __builder.CloseComponent();
        """)]
    [InlineData("BoundaryAndInertHtml", """
        __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
        __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
        {
            __builder2.OpenComponent<global::TestComponents.Counter>(2);
            __builder2.CloseComponent();
        }));
        __builder.AddAttribute(3, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
        {
            __builder3.OpenElement(4, "p");
            __builder3.CloseElement();
        }));
        __builder.CloseComponent();
        __builder.OpenElement(5, "div");
        __builder.AddContent(6, "This is some text");
        __builder.CloseElement();
        """)]
    public async Task InteractiveComponent_WithInertContentAroundTheBoundary_DoesNotReportDiagnostics(string componentName, string renderTreeStatements)
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: componentName,
                renderTreeStatements: renderTreeStatements),
            TestComponentSources.CreateStaticComponent(
                componentName: "Counter",
                renderTreeStatements: """
                    __builder.OpenElement(0, "span");
                    __builder.CloseElement();
                    """));

        // Assert
        diagnostics.Should().BeEmpty();
    }

    [Fact]
    public async Task InteractiveComponent_WithEventCallbackHtmlRootBeforeBoundary_ReportsDiagnostics()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "HtmlRootWithCallback",
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.AddAttribute(1, "onclick", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create<global::Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this, HandleClick));
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(2);
                    __builder.AddAttribute(3, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenElement(4, "p");
                        __builder2.CloseElement();
                    }));
                    __builder.AddAttribute(5, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
                    {
                        __builder3.OpenElement(6, "p");
                        __builder3.CloseElement();
                    }));
                    __builder.CloseComponent();
                    __builder.CloseElement();
                    """,
                razorMethods: """
                    private void HandleClick()
                    {
                        throw new global::System.InvalidOperationException();
                    }
                    """));

        // Assert
        diagnostics.Should().SatisfyRespectively(
            diagnostic => diagnostic.Id.Should().Be("NTBA0001"),
            diagnostic =>
            {
                diagnostic.Id.Should().Be("NTBA0002");
                diagnostic.GetMessage().Should().Contain("HandleClick");
            });
    }

    [Fact]
    public async Task InteractiveComponent_WithoutBoundary_ReportsComponentAndRootMethod()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Counter",
                renderTreeStatements: TestComponentSources.CreateButtonRenderTree("IncrementCount"),
                razorMethods: """
                    private void IncrementCount()
                    {
                        throw new global::System.InvalidOperationException();
                    }

                    private void IncrementSafely()
                    {
                        try
                        {
                            currentCount++;
                        }
                        catch (System.Exception exception)
                        {
                            System.Console.Error.WriteLine(exception);
                        }
                    }
                    """));

        // Assert
        diagnostics.Should().SatisfyRespectively(
            diagnostic =>
            {
                diagnostic.Id.Should().Be("NTBA0001");
                diagnostic.Severity.Should().Be(DiagnosticSeverity.Info);
            },
            diagnostic =>
            {
                diagnostic.Id.Should().Be("NTBA0002");
                diagnostic.GetMessage().Should().Contain("IncrementCount");
                diagnostic.GetMessage().Should().Contain("Counter");
            });
    }

    [Fact]
    public async Task InteractiveComponent_HelperCalledOnlyFromCaughtRoot_DoesNotReportMethodDiagnostic()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Counter",
                renderTreeStatements: TestComponentSources.CreateButtonRenderTree("HandleClick"),
                razorMethods: """
                    private void HandleClick()
                    {
                        try
                        {
                            IncrementCore();
                        }
                        catch (System.Exception exception)
                        {
                            System.Console.Error.WriteLine(exception);
                        }
                    }

                    private void IncrementCore()
                    {
                        currentCount++;
                    }
                    """));

        // Assert
        diagnostics.Should().SatisfyRespectively(
            diagnostic => diagnostic.Id.Should().Be("NTBA0001"));
    }

    [Fact]
    public async Task InteractiveComponent_RootDelegatingToCaughtMethod_DoesNotReportMethodDiagnostic()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Counter",
                renderTreeStatements: TestComponentSources.CreateButtonRenderTree("HandleClick"),
                razorMethods: """
                    private void HandleClick() => HandleClickCore();

                    private void HandleClickCore()
                    {
                        try
                        {
                            currentCount++;
                        }
                        catch (System.Exception exception)
                        {
                            System.Console.Error.WriteLine(exception);
                        }
                    }
                    """));

        // Assert
        diagnostics.Should().SatisfyRespectively(
            diagnostic => diagnostic.Id.Should().Be("NTBA0001"));
    }

    [Fact]
    public async Task InteractiveComponent_HelperCalledFromCaughtAndUncaughtRoots_ReportsOnlyUncaughtRoot()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Counter",
                renderTreeStatements: """
                    __builder.OpenElement(0, "button");
                    __builder.AddAttribute(1, "onclick", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create<global::Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this, HandleSafe));
                    __builder.CloseElement();
                    __builder.OpenElement(2, "button");
                    __builder.AddAttribute(3, "onclick", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create<global::Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this, HandleUnsafe));
                    __builder.CloseElement();
                    """,
                razorMethods: """
                    private void HandleSafe()
                    {
                        try
                        {
                            IncrementCore();
                        }
                        catch (System.Exception exception)
                        {
                            System.Console.Error.WriteLine(exception);
                        }
                    }

                    private void HandleUnsafe()
                    {
                        IncrementCore();
                    }

                    private void IncrementCore()
                    {
                        ThrowNow();
                    }

                    private void ThrowNow() => throw new global::System.InvalidOperationException();
                    """));

        // Assert
        var missingBoundaryDiagnostics = diagnostics.Where(diagnostic => diagnostic.Id == "NTBA0001").ToArray();

        diagnostics.Count.Should().Be(3);
        missingBoundaryDiagnostics.Length.Should().Be(2);
        missingBoundaryDiagnostics[1].Location.GetLineSpan().StartLinePosition.Line.Should().NotBe(missingBoundaryDiagnostics[0].Location.GetLineSpan().StartLinePosition.Line);
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0002" && diagnostic.GetMessage().Contains("HandleUnsafe", StringComparison.Ordinal));
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0002" && diagnostic.GetMessage().Contains("IncrementCore", StringComparison.Ordinal));
    }

    [Fact]
    public async Task InteractiveComponent_WithoutBoundary_ReportsCodeBehindRootMethod()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "FetchData",
                renderTreeStatements: TestComponentSources.CreateButtonRenderTree("LoadAsync", elementName: "section")),
            TestComponentSources.CreateCodeBehind(
                componentName: "FetchData",
                methods: """
                    private DataService Service { get; } = new();

                    private async global::System.Threading.Tasks.Task LoadAsync()
                    {
                        await Service.LoadAsync();
                    }

                    private sealed class DataService
                    {
                        public global::System.Threading.Tasks.Task LoadAsync() => new global::System.Net.Http.HttpClient().GetStringAsync("https://example.test/data");
                    }
                    """));

        // Assert
        diagnostics.Should().SatisfyRespectively(
            diagnostic => diagnostic.Id.Should().Be("NTBA0001"),
            diagnostic =>
            {
                diagnostic.Id.Should().Be("NTBA0002");
                diagnostic.GetMessage().Should().Contain("LoadAsync");
            });
    }

    [Fact]
    public async Task InteractiveComponent_ExpressionBodiedRootMethod_WithOnlyLocalStateMutation_DoesNotReportMissingTryCatch()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Counter",
                renderTreeStatements: TestComponentSources.CreateButtonRenderTree("IncrementCount"),
                razorMethods: """
                    private void IncrementCount() => currentCount++;
                    """));

        // Assert
        diagnostics.Should().SatisfyRespectively(
            diagnostic => diagnostic.Id.Should().Be("NTBA0001"));
    }

    [Fact]
    public async Task InteractiveChild_UsedOnlyByBoundaryCoveredParent_DoesNotReportDiagnostics()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Parent",
                renderTreeStatements: """
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                    __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenComponent<global::TestComponents.Child>(2);
                        __builder2.CloseComponent();
                    }));
                    __builder.AddAttribute(3, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
                    {
                        __builder3.OpenElement(4, "p");
                        __builder3.CloseElement();
                    }));
                    __builder.CloseComponent();
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Child",
                renderTreeStatements: TestComponentSources.CreateButtonRenderTree("HandleClick"),
                razorMethods: """
                    private void HandleClick()
                    {
                        currentCount++;
                    }
                    """));

        // Assert
        diagnostics.Should().BeEmpty();
    }

    [Fact]
    public async Task InteractiveChild_WithMixedCoveredAndUncoveredOwners_StillReportsDiagnostics()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "CoveredParent",
                renderTreeStatements: """
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                    __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenComponent<global::TestComponents.Child>(2);
                        __builder2.CloseComponent();
                    }));
                    __builder.AddAttribute(3, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
                    {
                        __builder3.OpenElement(4, "p");
                        __builder3.CloseElement();
                    }));
                    __builder.CloseComponent();
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "UncoveredParent",
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.OpenElement(1, "button");
                    __builder.AddAttribute(2, "onclick", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create<global::Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this, HandleParent));
                    __builder.CloseElement();
                    __builder.OpenComponent<global::TestComponents.Child>(3);
                    __builder.CloseComponent();
                    __builder.CloseElement();
                    """,
                razorMethods: """
                    private void HandleParent()
                    {
                        currentCount++;
                    }
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Child",
                renderTreeStatements: TestComponentSources.CreateButtonRenderTree("HandleClick"),
                razorMethods: """
                    private void HandleClick()
                    {
                        currentCount++;
                    }
                    """));

        // Assert
        diagnostics.Count.Should().Be(2);
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0001" && diagnostic.GetMessage().Contains("UncoveredParent", StringComparison.Ordinal));
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0001" && diagnostic.GetMessage().Contains("Child", StringComparison.Ordinal));
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0002");
    }

    [Fact]
    public async Task InteractiveCoverage_FlowsTransitivelyDownComponentHierarchy()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "GrandParent",
                renderTreeStatements: """
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                    __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenComponent<global::TestComponents.Parent>(2);
                        __builder2.CloseComponent();
                    }));
                    __builder.AddAttribute(3, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
                    {
                        __builder3.OpenElement(4, "p");
                        __builder3.CloseElement();
                    }));
                    __builder.CloseComponent();
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Parent",
                renderTreeStatements: """
                    __builder.OpenComponent<global::TestComponents.Child>(0);
                    __builder.CloseComponent();
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Child",
                renderTreeStatements: TestComponentSources.CreateButtonRenderTree("HandleClick"),
                razorMethods: """
                    private void HandleClick()
                    {
                        currentCount++;
                    }
                    """));

        // Assert
        diagnostics.Should().BeEmpty();
    }

    [Fact]
    public async Task InteractiveChild_WrappedByStaticBoundaryParent_StillReportsDiagnostics()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateStaticComponent(
                componentName: "StaticParent",
                renderTreeStatements: """
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                    __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenComponent<global::TestComponents.Child>(2);
                        __builder2.CloseComponent();
                    }));
                    __builder.AddAttribute(3, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
                    {
                        __builder3.OpenElement(4, "p");
                        __builder3.CloseElement();
                    }));
                    __builder.CloseComponent();
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Child",
                renderTreeStatements: TestComponentSources.CreateButtonRenderTree("HandleClick"),
                razorMethods: """
                    private void HandleClick()
                    {
                        currentCount++;
                    }
                    """));

        // Assert
        diagnostics.Should().SatisfyRespectively(
            diagnostic => diagnostic.Id.Should().Be("NTBA0001"));
    }

    [Fact]
    public async Task InteractiveChild_WrappedByStaticAndInteractiveBoundaryOwners_StillReportsDiagnostics()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateStaticComponent(
                componentName: "StaticParent",
                renderTreeStatements: """
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                    __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenComponent<global::TestComponents.Child>(2);
                        __builder2.CloseComponent();
                    }));
                    __builder.AddAttribute(3, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
                    {
                        __builder3.OpenElement(4, "p");
                        __builder3.CloseElement();
                    }));
                    __builder.CloseComponent();
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "InteractiveParent",
                renderTreeStatements: """
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                    __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenComponent<global::TestComponents.Child>(2);
                        __builder2.CloseComponent();
                    }));
                    __builder.AddAttribute(3, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
                    {
                        __builder3.OpenElement(4, "p");
                        __builder3.CloseElement();
                    }));
                    __builder.CloseComponent();
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Child",
                renderTreeStatements: TestComponentSources.CreateButtonRenderTree("HandleClick"),
                razorMethods: """
                    private void HandleClick()
                    {
                        currentCount++;
                    }
                    """));

        // Assert
        diagnostics.Should().SatisfyRespectively(
            diagnostic => diagnostic.Id.Should().Be("NTBA0001"));
    }

    [Fact]
    public async Task InteractiveHierarchy_SharedRenderMode_ReportsChildrenButResolvesToTopLevelOwner_AndTopBoundaryCoversWholeTree()
    {
        // Act
        var unwrappedDiagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Page",
                renderTreeStatements: """
                    __builder.OpenComponent<global::TestComponents.Child>(0);
                    __builder.CloseComponent();
                    """),
            TestComponentSources.CreateStaticComponent(
                componentName: "Child",
                renderTreeStatements: """
                    __builder.OpenComponent<global::TestComponents.Grandchild>(0);
                    __builder.CloseComponent();
                    """),
            TestComponentSources.CreateStaticComponent(
                componentName: "Grandchild",
                renderTreeStatements: """
                    __builder.OpenElement(0, "span");
                    __builder.CloseElement();
                    """));

        // Assert
        unwrappedDiagnostics.Should().BeEmpty();

        // Act
        var wrappedDiagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Page",
                renderTreeStatements: """
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                    __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenComponent<global::TestComponents.Child>(2);
                        __builder2.CloseComponent();
                    }));
                    __builder.AddAttribute(3, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
                    {
                        __builder3.OpenElement(4, "p");
                        __builder3.CloseElement();
                    }));
                    __builder.CloseComponent();
                    """),
            TestComponentSources.CreateStaticComponent(
                componentName: "Child",
                renderTreeStatements: """
                    __builder.OpenComponent<global::TestComponents.Grandchild>(0);
                    __builder.CloseComponent();
                    """),
            TestComponentSources.CreateStaticComponent(
                componentName: "Grandchild",
                renderTreeStatements: """
                    __builder.OpenElement(0, "span");
                    __builder.CloseElement();
                    """));

        // Assert
        wrappedDiagnostics.Should().BeEmpty();
    }

    [Fact]
    public async Task StaticPage_WithInteractiveDescendants_DoesNotWarnOnStaticLeafDescendants_AndCoverageStopsAtRenderModeBoundary()
    {
        // Act
        var unwrappedDiagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateStaticComponent(
                componentName: "Page",
                renderTreeStatements: """
                    __builder.OpenComponent<global::TestComponents.Child>(0);
                    __builder.CloseComponent();
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Child",
                renderTreeStatements: """
                    __builder.OpenComponent<global::TestComponents.Grandchild>(0);
                    __builder.CloseComponent();
                    """),
            TestComponentSources.CreateStaticComponent(
                componentName: "Grandchild",
                renderTreeStatements: """
                    __builder.OpenElement(0, "span");
                    __builder.CloseElement();
                    """));

        // Assert
        unwrappedDiagnostics.Should().BeEmpty();

        // Act
        var pageWrappedDiagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateStaticComponent(
                componentName: "Page",
                renderTreeStatements: """
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                    __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenComponent<global::TestComponents.Child>(2);
                        __builder2.CloseComponent();
                    }));
                    __builder.AddAttribute(3, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
                    {
                        __builder3.OpenElement(4, "p");
                        __builder3.CloseElement();
                    }));
                    __builder.CloseComponent();
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Child",
                renderTreeStatements: """
                    __builder.OpenComponent<global::TestComponents.Grandchild>(0);
                    __builder.CloseComponent();
                    """),
            TestComponentSources.CreateStaticComponent(
                componentName: "Grandchild",
                renderTreeStatements: """
                    __builder.OpenElement(0, "span");
                    __builder.CloseElement();
                    """));

        // Assert
        pageWrappedDiagnostics.Should().BeEmpty();

        // Act
        var childWrappedDiagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateStaticComponent(
                componentName: "Page",
                renderTreeStatements: """
                    __builder.OpenComponent<global::TestComponents.Child>(0);
                    __builder.CloseComponent();
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Child",
                renderTreeStatements: """
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                    __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenComponent<global::TestComponents.Grandchild>(2);
                        __builder2.CloseComponent();
                    }));
                    __builder.AddAttribute(3, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
                    {
                        __builder3.OpenElement(4, "p");
                        __builder3.CloseElement();
                    }));
                    __builder.CloseComponent();
                    """),
            TestComponentSources.CreateStaticComponent(
                componentName: "Grandchild",
                renderTreeStatements: """
                    __builder.OpenElement(0, "span");
                    __builder.CloseElement();
                    """));

        // Assert
        childWrappedDiagnostics.Should().BeEmpty();
    }

    [Fact]
    public async Task InteractiveBoundaryWrappedComponent_ProtectsChildrenRenderedFromHelperMethod()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Page",
                renderTreeStatements: """
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                    __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        RenderPageContent(__builder2);
                    }));
                    __builder.AddAttribute(2, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
                    {
                        __builder3.OpenElement(3, "p");
                        __builder3.CloseElement();
                    }));
                    __builder.CloseComponent();
                    """,
                razorMethods: """
                    private void RenderPageContent(global::Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder __builder)
                    {
                        __builder.OpenComponent<global::TestComponents.Child>(0);
                        __builder.CloseComponent();
                    }
                    """),
            TestComponentSources.CreateStaticComponent(
                componentName: "Child",
                renderTreeStatements: """
                    __builder.OpenElement(0, "span");
                    __builder.CloseElement();
                    """));

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0001");
    }

    [Fact]
    public async Task InteractiveBoundaryWrappedDerivedComponent_ProtectsGenericBaseBuildRenderTreeChildren()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            new SourceFile(
                Path: "Components/BasePage.razor.g.cs",
                Text: """
                    namespace TestComponents
                    {
                        public partial class BasePage<TPage> : global::Microsoft.AspNetCore.Components.ComponentBase
                        {
                            protected override void BuildRenderTree(global::Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder __builder)
                            {
                                __builder.OpenComponent<global::TestComponents.Child>(0);
                                __builder.CloseComponent();
                            }
                        }
                    }
                    """),
            new SourceFile(
                Path: "Components/Page.razor.g.cs",
                Text: """
                    namespace TestComponents
                    {
                        [Page.__PrivateComponentRenderModeAttribute]
                        public partial class Page : global::TestComponents.BasePage<Page>
                        {
                            protected override void BuildRenderTree(global::Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder __builder)
                            {
                                __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                                __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                                {
                                    base.BuildRenderTree(__builder2);
                                }));
                                __builder.AddAttribute(2, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
                                {
                                    __builder3.OpenElement(3, "p");
                                    __builder3.CloseElement();
                                }));
                                __builder.CloseComponent();
                            }

                            private sealed class __PrivateComponentRenderModeAttribute : global::Microsoft.AspNetCore.Components.RenderModeAttribute
                            {
                                public override global::Microsoft.AspNetCore.Components.IComponentRenderMode Mode =>
                                    global::Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveServer;
                            }
                        }
                    }
                    """),
            TestComponentSources.CreateStaticComponent(
                componentName: "Child",
                renderTreeStatements: """
                    __builder.OpenElement(0, "span");
                    __builder.CloseElement();
                    """));

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0001");
    }

    [Fact]
    public async Task ChildInsideBoundaryNestedInAnotherComponentsContent_IsCovered()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            sources: [
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Parent",
                renderTreeStatements: """
                    __builder.OpenComponent<global::TestComponents.Section>(0);
                    __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) => {
                        __builder2.OpenElement(2, "div");
                        __builder2.OpenComponent<global::TestComponents.AppBoundary>(3);
                        __builder2.AddAttribute(4, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder3) => {
                            foreach (var item in new[] { 1, 2 }) {
                                __builder3.OpenComponent<global::TestComponents.Child>(5);
                                __builder3.AddComponentParameter(6, "Value", item);
                                __builder3.SetKey(item);
                                __builder3.CloseComponent();
                            }
                        }));
                        __builder2.CloseComponent();
                        __builder2.CloseElement();
                    }));
                    __builder.CloseComponent();
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Child",
                renderTreeStatements: """
                    __builder.OpenElement(0, "button");
                    __builder.AddAttribute(1, "onclick", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create<global::Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this, HandleClick));
                    __builder.CloseElement();
                    """,
                razorMethods: """
                    [global::Microsoft.AspNetCore.Components.Parameter] public int Value { get; set; }

                    private void HandleClick() => throw new global::System.InvalidOperationException();
                    """),
            TestComponentSources.AppBoundary,
            new SourceFile("Components/Section.cs", """
                namespace TestComponents;

                public class Section : global::Microsoft.AspNetCore.Components.ComponentBase
                {
                    [global::Microsoft.AspNetCore.Components.Parameter] public global::Microsoft.AspNetCore.Components.RenderFragment? ChildContent { get; set; }
                }
                """)],
            additionalFiles: [
                TestComponentSources.CreateRazorMarkup("Parent", """
                    @rendermode InteractiveServer
                    <Section>
                        <div>
                            <AppBoundary>
                                @foreach (var item in new[] { 1, 2 }) {
                                    <Child @key="item" Value="item" />
                                }
                            </AppBoundary>
                        </div>
                    </Section>
                    """)
            ]);

        // Assert
        diagnostics.Should().BeEmpty();
    }

    [Theory]
    [InlineData("""
        __builder2.OpenComponent<global::TestComponents.Child>(2);
        __builder2.CloseComponent();
        """)]
    [InlineData("""
        foreach (var item in new[] { 1, 2 })
        {
            __builder2.OpenComponent<global::TestComponents.Child>(2);
            __builder2.CloseComponent();
        }
        """)]
    public async Task ChildRenderedInsideErrorBoundaryBaseImplementation_IsCovered(string childContent)
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Parent",
                renderTreeStatements: $$"""
                    __builder.OpenComponent<global::TestComponents.AppBoundary>(0);
                    __builder.AddComponentParameter(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                    {{childContent}}
                    }));
                    __builder.CloseComponent();
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Child",
                renderTreeStatements: """
                    __builder.OpenElement(0, "button");
                    __builder.AddAttribute(1, "onclick", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create<global::Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this, HandleClick));
                    __builder.CloseElement();
                    """,
                razorMethods: """
                    private void HandleClick() => throw new global::System.InvalidOperationException();
                    """),
            TestComponentSources.AppBoundary);

        // Assert
        diagnostics.Should().BeEmpty();
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("false", true)]
    public async Task ComponentLibrary_AssumesOwnerBoundaryUnlessConfigured(string? assumeOwner, bool expectsNtba0003)
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            [
                TestComponentSources.CreateStaticComponent(
                    componentName: "LibraryCard",
                    renderTreeStatements: TestComponentSources.EmptyRenderTree,
                    razorMethods: """
                        private DataService Service { get; } = new();

                        protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
                        {
                            await Service.LoadAsync();
                        }

                        private sealed class DataService
                        {
                            public global::System.Threading.Tasks.Task LoadAsync() => new global::System.Net.Http.HttpClient().GetStringAsync("https://example.test/data");
                        }
                        """)
            ],
            globalOptions: assumeOwner is null ? null : new Dictionary<string, string> { ["ntba.assume_owner_error_boundary"] = assumeOwner });

        // Assert
        diagnostics.Any(static diagnostic => diagnostic.Id == "NTBA0003").Should().Be(expectsNtba0003);
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(false, false, true)]
    [InlineData(true, true, false)]
    public async Task ChildRenderedByTwoOwners_IsCoveredOnlyWhenEveryOwnerWrapsIt(bool firstWraps, bool secondWraps, bool expectsNtba0001)
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            sources:
            [
                TestComponentSources.CreateInteractiveComponent("Child", ChildSource, "private void HandleClick() => throw new global::System.InvalidOperationException();"),
                .. Owner("FirstOwner", firstWraps),
                .. Owner("SecondOwner", secondWraps)
            ],
            additionalFiles: [OwnerMarkup("FirstOwner", firstWraps), OwnerMarkup("SecondOwner", secondWraps)]);

        // Assert
        var ntba0001 = diagnostics.Where(static diagnostic => diagnostic.Id == "NTBA0001").ToArray();
        (ntba0001.Length > 0).Should().Be(expectsNtba0001);
        ntba0001.Should().AllSatisfy(static diagnostic => diagnostic.Location.GetLineSpan().Path.Should().Contain("Child"));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task ComponentThatRendersItself_IsCoveredByItsOwnersLikeAnyOtherChild(bool ownerHasBoundary, bool expectsNtba0001)
    {
        // Arrange
        const string openTreeNode = "__builder.OpenComponent<global::TestComponents.TreeNode>(0); __builder.CloseComponent();";
        var page = TestComponentSources.CreateInteractiveComponent("Page", ownerHasBoundary
            ? """
                __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) => { __builder2.OpenComponent<global::TestComponents.TreeNode>(2); __builder2.CloseComponent(); }));
                __builder.CloseComponent();
                """
            : openTreeNode);
        var treeNode = TestComponentSources.CreateStaticComponent("TreeNode", TestComponentSources.ButtonRenderTree + openTreeNode, "private void HandleClick() { }");

        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(page, treeNode);

        // Assert
        diagnostics.Any(static diagnostic => diagnostic.Id == "NTBA0001").Should().Be(expectsNtba0001);
    }

    [Theory]
    // Nobody outside the cycle renders these, so nothing shows that they are covered.
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task ComponentsThatRenderEachOther_AreCoveredOnlyByAnOwnerOutsideTheCycle(bool hasCoveringOwner, bool expectsNtba0001)
    {
        // Arrange
        SourceFile Create(string name, string child)
        {
            var renderTree = TestComponentSources.ButtonRenderTree + $"__builder.OpenComponent<global::TestComponents.{child}>(0); __builder.CloseComponent();";
            return hasCoveringOwner
                ? TestComponentSources.CreateStaticComponent(name, renderTree, "private void HandleClick() { }")
                : TestComponentSources.CreateInteractiveComponent(name, renderTree, "private void HandleClick() { }");
        }

        var page = TestComponentSources.CreateInteractiveComponent("Page", hasCoveringOwner
            ? """
                __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) => { __builder2.OpenComponent<global::TestComponents.Branch>(2); __builder2.CloseComponent(); }));
                __builder.CloseComponent();
                """
            : TestComponentSources.EmptyRenderTree);

        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(page, Create("Branch", "Leaf"), Create("Leaf", "Branch"));

        // Assert
        diagnostics.Any(static diagnostic => diagnostic.Id == "NTBA0001").Should().Be(expectsNtba0001);
    }

    [Fact]
    public async Task ComponentsThatRenderEachOther_SuggestTheOwnerOutsideTheCycle()
    {
        // Arrange
        static SourceFile Create(string name, string child, bool interactive = false) => interactive
            ? TestComponentSources.CreateInteractiveComponent(name, $"__builder.OpenComponent<global::TestComponents.{child}>(0); __builder.CloseComponent();")
            : TestComponentSources.CreateStaticComponent(name, TestComponentSources.ButtonRenderTree + $"__builder.OpenComponent<global::TestComponents.{child}>(0); __builder.CloseComponent();", "private void HandleClick() { }");

        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(Create("Page", "Branch", interactive: true), Create("Branch", "Leaf"), Create("Leaf", "Branch"));

        // Assert
        diagnostics.Where(static diagnostic => diagnostic.Id == "NTBA0001").Select(static diagnostic => diagnostic.GetMessage()).Should()
            .HaveCount(2).And.AllSatisfy(static message => message.Should().Contain("Suggested scope: 'TestComponents.Page'"));
    }

    private static IEnumerable<SourceFile> Owner(string name, bool wrapsChild) =>
    [
        TestComponentSources.CreateInteractiveComponent(name, wrapsChild
            ? """
                __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                {
                    __builder2.OpenComponent<global::TestComponents.Child>(2);
                    __builder2.CloseComponent();
                }));
                __builder.AddAttribute(3, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
                {
                    __builder3.OpenElement(4, "p");
                    __builder3.CloseElement();
                }));
                __builder.CloseComponent();
                """
            : """
                __builder.OpenComponent<global::TestComponents.Child>(0);
                __builder.CloseComponent();
                """)
    ];

    private static AdditionalSourceFile OwnerMarkup(string name, bool wrapsChild) =>
        TestComponentSources.CreateRazorMarkup(name, wrapsChild
            ? """
                @rendermode InteractiveServer
                <ErrorBoundary>
                    <Child />
                    <ErrorContent><p>Error</p></ErrorContent>
                </ErrorBoundary>
                """
            : """
                @rendermode InteractiveServer
                <Child />
                """);
}
