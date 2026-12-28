using NT.BlazorAnalyzer.Support;

namespace NT.BlazorAnalyzer.BlazorErrorHandlingAnalyzerTests;

public sealed class Ntba0003Tests
{
    [Fact]
    public async Task LifecycleMethod_WithoutTryCatch_ReportsNtba0003()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "LifecycleComponent",
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.CloseElement();
                    """,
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
                    """));

        // Assert
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0003");
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0002" && diagnostic.GetMessage().Contains("OnInitializedAsync", StringComparison.Ordinal));
    }

    [Fact]
    public async Task LifecycleMethod_WithOnlyBoundaryProtectedStaticUsages_DoesNotReportNtba0003()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateStaticComponent(
                componentName: "LifecycleComponent",
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.CloseElement();
                    """,
                razorMethods: """
                    private DataService Service { get; } = new();

                    protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
                    {
                        await Service.LoadAsync();
                    }

                    private sealed class DataService
                    {
                        public async global::System.Threading.Tasks.Task LoadAsync()
                        {
                            await global::System.Threading.Tasks.Task.Yield();
                            await new global::System.Net.Http.HttpClient().GetStringAsync("https://example.test/data");
                        }
                    }
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Page",
                renderTreeStatements: """
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                    __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenComponent<global::TestComponents.LifecycleComponent>(2);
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
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0003");
    }

    [Fact]
    public async Task LifecycleMethod_WithOnlyNestedBoundaryProtectedStaticUsages_DoesNotReportNtba0003()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateStaticComponent(
                componentName: "LifecycleComponent",
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.CloseElement();
                    """,
                razorMethods: """
                    private DataService Service { get; } = new();

                    protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
                    {
                        await Service.LoadAsync();
                    }

                    private sealed class DataService
                    {
                        public async global::System.Threading.Tasks.Task LoadAsync()
                        {
                            await global::System.Threading.Tasks.Task.Yield();
                            await new global::System.Net.Http.HttpClient().GetStringAsync("https://example.test/data");
                        }
                    }
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Page",
                renderTreeStatements: """
                    __builder.OpenElement(0, "section");
                    __builder.OpenElement(1, "h1");
                    __builder.CloseElement();
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(2);
                    __builder.AddAttribute(3, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenComponent<global::TestComponents.LifecycleComponent>(4);
                        __builder2.CloseComponent();
                    }));
                    __builder.AddAttribute(5, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
                    {
                        __builder3.OpenElement(6, "p");
                        __builder3.CloseElement();
                    }));
                    __builder.CloseComponent();
                    __builder.CloseElement();
                    """));

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0003");
    }

    [Fact]
    public async Task LifecycleMethod_WithOnlyRazorMarkupBoundaryProtectedStaticUsages_DoesNotReportNtba0003()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            sources:
            [
                TestComponentSources.CreateStaticComponent(
                    componentName: "LifecycleComponent",
                    renderTreeStatements: """
                        __builder.OpenElement(0, "div");
                        __builder.CloseElement();
                        """,
                    razorMethods: """
                        private DataService Service { get; } = new();

                        protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
                        {
                            await Service.LoadAsync();
                        }

                        private sealed class DataService
                        {
                            public async global::System.Threading.Tasks.Task LoadAsync()
                            {
                                await global::System.Threading.Tasks.Task.Yield();
                                await new global::System.Net.Http.HttpClient().GetStringAsync("https://example.test/data");
                            }
                        }
                        """),
                TestComponentSources.CreateInteractiveComponent(
                    componentName: "Page",
                    renderTreeStatements: """
                        __builder.OpenElement(0, "section");
                        __builder.CloseElement();
                        """)
            ],
            additionalFiles:
            [
                TestComponentSources.CreateRazorMarkup(
                    componentName: "Page",
                    markup: """
                        <ErrorBoundary>
                            <LifecycleComponent />
                        </ErrorBoundary>
                        """)
            ]);

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0003");
    }

    [Fact]
    public async Task LifecycleMethod_WithOnlyRootBoundaryProtectedRenderBuilderHelperUsages_DoesNotReportNtba0003()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateStaticComponent(
                componentName: "LifecycleComponent",
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.CloseElement();
                    """,
                razorMethods: """
                    private DataService Service { get; } = new();

                    protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
                    {
                        await Service.LoadAsync();
                    }

                    private sealed class DataService
                    {
                        public async global::System.Threading.Tasks.Task LoadAsync()
                        {
                            await global::System.Threading.Tasks.Task.Yield();
                            await new global::System.Net.Http.HttpClient().GetStringAsync("https://example.test/data");
                        }
                    }
                    """),
            new SourceFile(
                Path: "Components/Page.razor.g.cs",
                Text: """
                    namespace TestComponents
                    {
                        [Page.__PrivateComponentRenderModeAttribute]
                        public partial class Page : global::Microsoft.AspNetCore.Components.ComponentBase
                        {
                            protected override void BuildRenderTree(global::Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder __builder)
                            {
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
                            }

                            protected void RenderPageContent(global::Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder __builder)
                            {
                                __builder.OpenComponent<global::TestComponents.LifecycleComponent>(4);
                                __builder.CloseComponent();
                            }

                            private sealed class __PrivateComponentRenderModeAttribute : global::Microsoft.AspNetCore.Components.RenderModeAttribute
                            {
                                public override global::Microsoft.AspNetCore.Components.IComponentRenderMode Mode =>
                                    global::Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveServer;
                            }
                        }
                    }
                    """));

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0003");
    }

    [Fact]
    public async Task AbstractLifecycleMethod_WithOnlyBoundaryProtectedConcreteDerivedUsages_DoesNotReportNtba0003()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            new SourceFile(
                Path: "Components/BaseLifecycleComponent.razor.g.cs",
                Text: """
                    namespace TestComponents
                    {
                        public abstract partial class BaseLifecycleComponent : global::Microsoft.AspNetCore.Components.ComponentBase
                        {
                            private DataService Service { get; } = new();

                            protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
                            {
                                await Service.LoadAsync();
                            }

                            protected override void BuildRenderTree(global::Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder __builder)
                            {
                                __builder.OpenElement(0, "div");
                                __builder.CloseElement();
                            }

                            private sealed class DataService
                            {
                                public async global::System.Threading.Tasks.Task LoadAsync()
                                {
                                    await global::System.Threading.Tasks.Task.Yield();
                                    await new global::System.Net.Http.HttpClient().GetStringAsync("https://example.test/data");
                                }
                            }
                        }
                    }
                    """),
            new SourceFile(
                Path: "Components/ConcreteLifecycleComponent.cs",
                Text: """
                    namespace TestComponents;

                    [ConcreteLifecycleComponent.__PrivateComponentRenderModeAttribute]
                    public sealed class ConcreteLifecycleComponent : BaseLifecycleComponent
                    {
                        private sealed class __PrivateComponentRenderModeAttribute : global::Microsoft.AspNetCore.Components.RenderModeAttribute
                        {
                            public override global::Microsoft.AspNetCore.Components.IComponentRenderMode Mode =>
                                global::Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveServer;
                        }
                    }
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Page",
                renderTreeStatements: """
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                    __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenComponent<global::TestComponents.ConcreteLifecycleComponent>(2);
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
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0003");
    }

    [Fact]
    public async Task GenericAbstractLifecycleMethod_WithOnlyBoundaryProtectedClassOnlyDerivedUsages_DoesNotReportNtba0003()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            new SourceFile(
                Path: "Components/GenericLifecycleComponent.razor.g.cs",
                Text: """
                    namespace TestComponents
                    {
                        public abstract partial class GenericLifecycleComponent<TItem, TKey> : global::Microsoft.AspNetCore.Components.ComponentBase
                        {
                            private DataService Service { get; } = new();

                            protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
                            {
                                await Service.LoadAsync();
                            }

                            protected override void BuildRenderTree(global::Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder __builder)
                            {
                                __builder.OpenElement(0, "div");
                                __builder.CloseElement();
                            }

                            private sealed class DataService
                            {
                                public async global::System.Threading.Tasks.Task LoadAsync()
                                {
                                    await global::System.Threading.Tasks.Task.Yield();
                                    await new global::System.Net.Http.HttpClient().GetStringAsync("https://example.test/data");
                                }
                            }
                        }
                    }
                    """),
            new SourceFile(
                Path: "Components/ConcreteLifecycleComponent.cs",
                Text: """
                    namespace TestComponents;

                    [ConcreteLifecycleComponent.__PrivateComponentRenderModeAttribute]
                    public sealed class ConcreteLifecycleComponent : GenericLifecycleComponent<string, int>
                    {
                        private sealed class __PrivateComponentRenderModeAttribute : global::Microsoft.AspNetCore.Components.RenderModeAttribute
                        {
                            public override global::Microsoft.AspNetCore.Components.IComponentRenderMode Mode =>
                                global::Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveServer;
                        }
                    }
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Page",
                renderTreeStatements: """
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                    __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenComponent<global::TestComponents.ConcreteLifecycleComponent>(2);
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
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0003");
    }

    [Fact]
    public async Task LifecycleMethod_WithOnlyDialogDynamicComponentBoundaryProtectedUsages_DoesNotReportNtba0003()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateStaticComponent(
                componentName: "DynamicForm",
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.CloseElement();
                    """,
                razorMethods: """
                    private DataService Service { get; } = new();

                    protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
                    {
                        await Service.LoadAsync();
                    }

                    private sealed class DataService
                    {
                        public async global::System.Threading.Tasks.Task LoadAsync()
                        {
                            await global::System.Threading.Tasks.Task.Yield();
                            await new global::System.Net.Http.HttpClient().GetStringAsync("https://example.test/data");
                        }
                    }
                    """),
            new SourceFile(
                Path: "Components/FormDialog.razor.g.cs",
                Text: """
                    namespace TestComponents
                    {
                        public partial class FormDialog : global::Microsoft.AspNetCore.Components.ComponentBase
                        {
                            [global::Microsoft.AspNetCore.Components.Parameter]
                            public global::System.Type FormComponentType { get; set; } = default!;

                            protected override void BuildRenderTree(global::Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder __builder)
                            {
                                __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                                __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                                {
                                    __builder2.OpenComponent<global::Microsoft.AspNetCore.Components.DynamicComponent>(2);
                                    __builder2.AddAttribute(3, "Type", FormComponentType);
                                    __builder2.CloseComponent();
                                }));
                                __builder.AddAttribute(4, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
                                {
                                    __builder3.OpenElement(5, "p");
                                    __builder3.CloseElement();
                                }));
                                __builder.CloseComponent();
                            }
                        }
                    }
                    """),
            new SourceFile(
                Path: "Components/DialogLauncher.razor.g.cs",
                Text: """
                    namespace TestComponents
                    {
                        [DialogLauncher.__PrivateComponentRenderModeAttribute]
                        public partial class DialogLauncher : global::Microsoft.AspNetCore.Components.ComponentBase
                        {
                            private DialogService Dialog { get; } = new();

                            protected override void BuildRenderTree(global::Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder __builder)
                            {
                                __builder.OpenElement(0, "button");
                                __builder.AddAttribute(1, "onclick", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create(this, OpenDialogAsync));
                                __builder.CloseElement();
                            }

                            private global::System.Threading.Tasks.Task OpenDialogAsync() =>
                                Dialog.OpenAsync<FormDialog>(new()
                                {
                                    { nameof(FormDialog.FormComponentType), typeof(DynamicForm) }
                                });

                            private sealed class DialogService
                            {
                                public global::System.Threading.Tasks.Task OpenAsync<TComponent>(global::System.Collections.Generic.Dictionary<string, object?> parameters)
                                    where TComponent : global::Microsoft.AspNetCore.Components.IComponent =>
                                    global::System.Threading.Tasks.Task.CompletedTask;
                            }

                            private sealed class __PrivateComponentRenderModeAttribute : global::Microsoft.AspNetCore.Components.RenderModeAttribute
                            {
                                public override global::Microsoft.AspNetCore.Components.IComponentRenderMode Mode =>
                                    global::Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveServer;
                            }
                        }
                    }
                    """));

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0003");
    }

    [Fact]
    public async Task LifecycleMethod_WithOnlySelfBoundaryRoot_ReportsNtba0003()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "LifecycleComponent",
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
                    """,
                razorMethods: """
                    private DataService Service { get; } = new();

                    protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
                    {
                        await Service.LoadAsync();
                    }

                    private sealed class DataService
                    {
                        public async global::System.Threading.Tasks.Task LoadAsync()
                        {
                            await global::System.Threading.Tasks.Task.Yield();
                            await new global::System.Net.Http.HttpClient().GetStringAsync("https://example.test/data");
                        }
                    }
                    """));

        // Assert
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0003");
    }

    [Fact]
    public async Task LifecycleMethod_WithMixedBoundaryProtectedAndUnprotectedStaticUsages_ReportsNtba0003()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateStaticComponent(
                componentName: "LifecycleComponent",
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.CloseElement();
                    """,
                razorMethods: """
                    private DataService Service { get; } = new();

                    protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
                    {
                        await Service.LoadAsync();
                    }

                    private sealed class DataService
                    {
                        public async global::System.Threading.Tasks.Task LoadAsync()
                        {
                            await global::System.Threading.Tasks.Task.Yield();
                            await new global::System.Net.Http.HttpClient().GetStringAsync("https://example.test/data");
                        }
                    }
                    """),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "WrappedPage",
                renderTreeStatements: """
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                    __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenComponent<global::TestComponents.LifecycleComponent>(2);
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
                    __builder.OpenComponent<global::TestComponents.LifecycleComponent>(0);
                    __builder.CloseComponent();
                    """));

        // Assert
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0003");
    }

    [Theory]
    [InlineData("TrivialLifecycleComponent", """
        protected override void OnParametersSet()
        {
            currentCount++;
        }
        """)]
    [InlineData("NormalizedLifecycleComponent", """
        private Dto Value { get; } = new();
        private global::System.Collections.Generic.HashSet<string> selectedEmails = [];
        private Model model = new();

        protected override void OnParametersSet()
        {
            base.OnParametersSet();
            selectedEmails = global::System.Linq.Enumerable.ToHashSet(Value.Emails);
            model = new Model
            {
                Name = Value.Name
            };
        }

        private sealed class Dto
        {
            public global::System.Collections.Generic.IEnumerable<string> Emails { get; } = [];

            public string Name { get; } = "";
        }

        private sealed class Model
        {
            public string Name { get; set; } = "";
        }
        """)]
    [InlineData("ReflectionLifecycleComponent", """
        private global::System.Reflection.PropertyInfo[] properties = [];

        protected override void OnInitialized()
        {
            base.OnInitialized();
            var type = global::System.Nullable.GetUnderlyingType(typeof(int?)) ?? typeof(int?);
            properties = global::System.Linq.Enumerable.ToArray(
                global::System.Linq.Enumerable.Where(type.GetProperties(), static property => property.CanRead));
        }
        """)]
    [InlineData("GuardLifecycleComponent", """
        [global::Microsoft.AspNetCore.Components.Parameter]
        public string? Value { get; set; }

        protected override void OnParametersSet()
        {
            base.OnParametersSet();
            if (Value is null)
            {
                throw new global::System.ArgumentNullException(nameof(Value));
            }
        }
        """)]
    [InlineData("BaseSetParametersLifecycleComponent", """
        public override async global::System.Threading.Tasks.Task SetParametersAsync(global::Microsoft.AspNetCore.Components.ParameterView parameters)
        {
            await base.SetParametersAsync(parameters);
        }
        """)]
    [InlineData("DelegatedLifecycleComponent", """
        private Logger Logger { get; } = new Logger();

        protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
            => await RunSafelyAsync();

        private async global::System.Threading.Tasks.Task RunSafelyAsync()
        {
            try
            {
                await LoadAsync();
            }
            catch (global::System.Exception ex)
            {
                Logger.LogError(ex);
            }
        }

        private async global::System.Threading.Tasks.Task LoadAsync()
        {
            await global::System.Threading.Tasks.Task.Yield();
            await new global::System.Net.Http.HttpClient().GetStringAsync("https://example.test/data");
        }

        private sealed class Logger
        {
            public void LogError(global::System.Exception ex)
            {
            }
        }
        """)]
    [InlineData("BaseCallDelegatedLifecycleComponent", """
        private Logger Logger { get; } = new Logger();

        protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
        {
            await base.OnInitializedAsync();
            await RunSafelyAsync();
        }

        private async global::System.Threading.Tasks.Task RunSafelyAsync()
        {
            try
            {
                await LoadAsync();
            }
            catch (global::System.Exception ex)
            {
                Logger.LogError(ex);
            }
        }

        private async global::System.Threading.Tasks.Task LoadAsync()
        {
            await global::System.Threading.Tasks.Task.Yield();
            await new global::System.Net.Http.HttpClient().GetStringAsync("https://example.test/data");
        }

        private sealed class Logger
        {
            public void LogError(global::System.Exception ex)
            {
            }
        }
        """)]
    [InlineData("HandledLifecycleComponent", """
        private DataService Service { get; } = new();
        private Logger Logger { get; } = new Logger();

        protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
        {
            try
            {
                await Service.LoadAsync();
            }
            catch (global::System.Exception ex)
            {
                Logger.LogError(ex);
            }
        }

        private sealed class DataService
        {
            public global::System.Threading.Tasks.Task LoadAsync() => new global::System.Net.Http.HttpClient().GetStringAsync("https://example.test/data");
        }

        private sealed class Logger
        {
            public void LogError(global::System.Exception ex)
            {
            }
        }
        """)]
    [InlineData("DelegatedValidationComponent", """
        [global::Microsoft.AspNetCore.Components.Parameter]
        public string? Value { get; set; }

        protected override void OnParametersSet()
        {
            base.OnParametersSet();
            ValidateParameters();
        }

        private void ValidateParameters()
        {
            if (Value is null)
            {
                throw new global::System.ArgumentNullException(nameof(Value));
            }
        }
        """)]
    [InlineData("CultureComponent", """
        [global::Microsoft.AspNetCore.Components.Parameter]
        public string CultureCode { get; set; } = "en-US";

        private global::System.Globalization.CultureInfo Culture { get; set; } = default!;

        protected override void OnParametersSet()
        {
            base.OnParametersSet();
            Culture = global::System.Globalization.CultureInfo.GetCultureInfo(CultureCode);
        }
        """)]
    public async Task LifecycleMethod_WithoutUnhandledFailures_DoesNotReportNtba0003(string componentName, string razorMethods)
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: componentName,
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.CloseElement();
                    """,
                razorMethods: razorMethods));

        // Assert
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0003");
    }

    [Fact]
    public async Task LifecycleMethod_WithHandledAndUnhandledFailureProneWork_ReportsNtba0003()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "PartiallyHandledLifecycleComponent",
                renderTreeStatements: """
                    __builder.OpenElement(0, "div");
                    __builder.CloseElement();
                    """,
                razorMethods: """
                    private DataService Service { get; } = new();
                    private Logger Logger { get; } = new Logger();

                    protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
                    {
                        try
                        {
                            await Service.LoadAsync();
                        }
                        catch (global::System.Exception ex)
                        {
                            Logger.LogError(ex);
                        }

                        await Service.LoadAsync();
                    }

                    private sealed class DataService
                    {
                        public global::System.Threading.Tasks.Task LoadAsync() => new global::System.Net.Http.HttpClient().GetStringAsync("https://example.test/data");
                    }

                    private sealed class Logger
                    {
                        public void LogError(global::System.Exception ex)
                        {
                        }
                    }
                    """));

        // Assert
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0003");
    }

    [Fact]
    public async Task LifecycleMethod_WithOnlyNestedLocalFunction_DoesNotReportNtba0003()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "NestedLifecycleComponent",
                renderTreeStatements: """
                    var sequence = 0;
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(sequence++);
                    __builder.AddAttribute(sequence++, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenElement(sequence++, "div");
                        __builder2.CloseElement();
                    }));
                    __builder.AddAttribute(sequence++, "ErrorContent", (global::Microsoft.AspNetCore.Components.RenderFragment<global::System.Exception>)(__error => (__builder3) =>
                    {
                        __builder3.OpenElement(sequence++, "p");
                        __builder3.CloseElement();
                    }));
                    __builder.CloseComponent();
                    """,
                razorMethods: """
                    protected override void OnParametersSet()
                    {
                        void Nested()
                        {
                            throw new global::System.InvalidOperationException();
                        }
                    }
                    """));

        // Assert
        diagnostics.Should().BeEmpty();
    }

    [Fact]
    public async Task LifecycleMethod_GenericStaticChildInsideBoundary_DoesNotReportNtba0003()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            CreateGenericGrid(),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Page",
                renderTreeStatements: """
                    __builder.OpenComponent<global::Microsoft.AspNetCore.Components.Web.ErrorBoundary>(0);
                    __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) =>
                    {
                        __builder2.OpenComponent<global::TestComponents.Grid<int>>(2);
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
        diagnostics.Should().NotContain(diagnostic => diagnostic.Id == "NTBA0003");
    }

    [Fact]
    public async Task LifecycleMethod_GenericStaticChildWithoutBoundary_ReportsNtba0003()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            CreateGenericGrid(),
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Page",
                renderTreeStatements: """
                    __builder.OpenComponent<global::TestComponents.Grid<int>>(0);
                    __builder.CloseComponent();
                    """));

        // Assert
        diagnostics.Should().Contain(diagnostic => diagnostic.Id == "NTBA0003");
    }

    private static SourceFile CreateGenericGrid()
    {
        var grid = TestComponentSources.CreateStaticComponent(
            componentName: "Grid",
            renderTreeStatements: """
                __builder.OpenElement(0, "div");
                __builder.CloseElement();
                """,
            razorMethods: """
                private DataService Service { get; } = new();

                protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
                {
                    await Service.LoadAsync();
                }

                private sealed class DataService
                {
                    public async global::System.Threading.Tasks.Task LoadAsync()
                    {
                        await global::System.Threading.Tasks.Task.Yield();
                        await new global::System.Net.Http.HttpClient().GetStringAsync("https://example.test/data");
                    }
                }
                """);

        return grid with { Text = grid.Text.Replace("public partial class Grid :", "public partial class Grid<TItem> :", StringComparison.Ordinal) };
    }
}
