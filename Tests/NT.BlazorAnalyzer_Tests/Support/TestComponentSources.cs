namespace NT.BlazorAnalyzer.Support;

internal static class TestComponentSources
{
    /// <summary>A render tree with no interactive region.</summary>
    public const string EmptyRenderTree = """
        __builder.OpenElement(0, "div");
        __builder.CloseElement();
        """;

    /// <summary>A button whose click calls <c>HandleClick</c>.</summary>
    public const string ButtonRenderTree = """
        __builder.OpenElement(0, "button");
        __builder.AddAttribute(1, "onclick", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create<global::Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this, HandleClick));
        __builder.CloseElement();
        """;

    /// <summary>A boundary that derives from <c>ErrorBoundaryBase</c> rather than <c>ErrorBoundary</c>.</summary>
    public static readonly SourceFile AppBoundary = new(
        "Boundaries/AppBoundary.cs",
        """
        namespace TestComponents;

        public class AppBoundary : global::Microsoft.AspNetCore.Components.ErrorBoundaryBase
        {
            protected override global::System.Threading.Tasks.Task OnErrorAsync(global::System.Exception exception) => global::System.Threading.Tasks.Task.CompletedTask;
        }
        """);

    /// <summary>An element whose click calls the named handler.</summary>
    public static string CreateButtonRenderTree(string handlerName, string elementName = "button") =>
        $$"""
        __builder.OpenElement(0, "{{elementName}}");
        __builder.AddAttribute(1, "onclick", global::Microsoft.AspNetCore.Components.EventCallback.Factory.Create<global::Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this, {{handlerName}}));
        __builder.CloseElement();
        """;

    public static SourceFile CreateInteractiveComponent(
        string componentName,
        string renderTreeStatements,
        string? razorMethods = null,
        string baseType = "global::Microsoft.AspNetCore.Components.ComponentBase",
        string @namespace = "TestComponents") =>
        CreateComponent(componentName, renderTreeStatements, razorMethods, baseType, @namespace, interactive: true);

    public static SourceFile CreateStaticComponent(
        string componentName,
        string renderTreeStatements,
        string? razorMethods = null,
        string baseType = "global::Microsoft.AspNetCore.Components.ComponentBase",
        string @namespace = "TestComponents") =>
        CreateComponent(componentName, renderTreeStatements, razorMethods, baseType, @namespace, interactive: false);

    public static SourceFile CreateCodeBehind(
        string componentName,
        string methods,
        string @namespace = "TestComponents") =>
        new(
            Path: $"Components/{componentName}.razor.cs",
            Text: $$"""
                namespace {{@namespace}};

                public partial class {{componentName}}
                {
                {{Indent(methods, 1)}}
                }
                """);

    public static SourceFile CreateCustomBoundary(
        string boundaryName,
        string @namespace = "TestComponents") =>
        new(
            Path: $"Components/{boundaryName}.cs",
            Text: $$"""
                namespace {{@namespace}};

                public class {{boundaryName}} : global::Microsoft.AspNetCore.Components.Web.ErrorBoundary
                {
                }
                """);

    public static AdditionalSourceFile CreateRazorMarkup(string componentName, string markup) =>
        new(
            Path: $"Components/{componentName}.razor",
            Text: markup);

    private static SourceFile CreateComponent(
        string componentName,
        string renderTreeStatements,
        string? razorMethods,
        string baseType,
        string @namespace,
        bool interactive)
    {
        var attribute = interactive
            ? $"[{@namespace}.{componentName}.__PrivateComponentRenderModeAttribute]{Environment.NewLine}"
            : string.Empty;

        var renderModeAttribute = interactive
            ? $$"""

                    private sealed class __PrivateComponentRenderModeAttribute : global::Microsoft.AspNetCore.Components.RenderModeAttribute
                    {
                        public override global::Microsoft.AspNetCore.Components.IComponentRenderMode Mode =>
                            global::Microsoft.AspNetCore.Components.Web.RenderMode.InteractiveServer;
                    }
                """
            : string.Empty;

        var methods = string.IsNullOrWhiteSpace(razorMethods)
            ? string.Empty
            : $$"""

                #line 100 "Components/{{componentName}}.razor"
                {{Indent(razorMethods, 2)}}
                #line default
                #line hidden
                """;

        return new SourceFile(
            Path: $"Components/{componentName}.razor.g.cs",
            Text: $$"""
                namespace {{@namespace}}
                {
                    {{attribute}}public partial class {{componentName}} : {{baseType}}
                    {
                        protected override void BuildRenderTree(global::Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder __builder)
                        {
                {{Indent(renderTreeStatements, 3)}}
                        }
                {{methods}}{{renderModeAttribute}}
                    }
                }
                """);
    }

    private static string Indent(string value, int level)
    {
        var indentation = new string(' ', level * 4);
        return string.Join(Environment.NewLine, value.Split(Environment.NewLine).Select(line => indentation + line));
    }
}
