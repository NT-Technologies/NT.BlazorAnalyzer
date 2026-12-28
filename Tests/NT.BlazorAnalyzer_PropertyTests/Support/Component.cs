using System.Collections.Immutable;

namespace NT.BlazorAnalyzer.Support;

/// <summary>A generated interactive component. Its button calls <c>HandleClick</c>, and a timer and an application event call its other handlers.</summary>
internal sealed record Component(string Name, ImmutableArray<Method> Methods)
{
    /// <summary>Handles every failure of the statements in <c>{0}</c> the way the rule pages recommend.</summary>
    public const string HandledBody = "{ try { {0} } catch (global::System.Exception exception) { _ = DispatchExceptionAsync(exception); } }";

    /// <summary>A body with comments and directives wherever a code fix could lose them.</summary>
    public const string CommentedBody = "{ // start\n#region work\n/* first */ {0} // last\n// end\n#endregion\n} // after";

    private const string Members = """
        [global::Microsoft.AspNetCore.Components.Inject] private global::Microsoft.JSInterop.IJSRuntime JS { get; set; } = default!;
        private readonly global::System.Timers.Timer timer = new();
        private IDataService Service { get; } = null!;
        private IHelper Helper { get; } = null!;
        private int count;
        public interface IDataService { global::System.Threading.Tasks.Task LoadAsync(); void Save(); event global::System.EventHandler Changed; }
        public interface IHelper { global::System.Threading.Tasks.Task RunAsync(); }
        """;

    // The statement kinds cover each decision the analyzers make: JS interop, known I/O, operational names, no evidence, and harmless code.
    private static readonly Gen<string> Simple = Gen.OneOf(
        "count++;",
        "await JS.InvokeAsync<object>(\"app.run\", []);",
        "await new global::System.Net.Http.HttpClient().GetStringAsync(\"https://example.test\");",
        "await Service.LoadAsync();",
        "Service.Save();",
        "await Helper.RunAsync();",
        "await InvokeAsync(StateHasChanged);",
        "_ = Service.LoadAsync();",
        "throw new global::System.InvalidOperationException();");

    private static readonly Gen<string> Statement = Gen.OneOf(
        Simple,
        Simple.Select(static statement => $"if (count > 0) {{ {statement} }}"),
        Simple.Select(static statement => $"foreach (var item in new[] {{ 1, 2 }}) {{ {statement} }}"),
        Simple.Select(static statement => $"try {{ {statement} }} catch (global::System.OperationCanceledException) {{ }}"),
        Simple.Select(static statement => $"try {{ {statement} }} catch (global::System.Exception) {{ }}"),
        Simple.Select(static statement => $"try {{ {statement} }} catch // why\n{{ /* ignored */ }}"),
        Simple.Select(static statement => $"try {{ {statement} }} finally {{ count = 0; }}"));

    private static readonly (string Name, string Signature)[] Signatures =
    [
        ("OnInitializedAsync", "protected override async global::System.Threading.Tasks.Task OnInitializedAsync()"),
        ("OnParametersSetAsync", "protected override async global::System.Threading.Tasks.Task OnParametersSetAsync()"),
        ("OnAfterRenderAsync", "protected override async global::System.Threading.Tasks.Task OnAfterRenderAsync(bool firstRender)"),
        ("DisposeAsync", "public async global::System.Threading.Tasks.ValueTask DisposeAsync()"),
        ("HandleElapsed", "private async void HandleElapsed(object? sender, global::System.Timers.ElapsedEventArgs args)"),
        ("HandleChanged", "private async void HandleChanged(object? sender, global::System.EventArgs args)"),
        ("Unused", "private async void Unused()"),
        ("HandleClick", "private async global::System.Threading.Tasks.Task HandleClick()"),
    ];

    /// <summary>Components with one to three statements in each method.</summary>
    public static readonly Gen<Component> Any =
        Statement.Array[1, 3].Array[Signatures.Length].Select(static bodies => new Component(
            "Generated",
            [.. Signatures.Select((method, index) => new Method(method.Name, method.Signature, [.. bodies[index]]))]));

    /// <summary>The members, with every method body in the given shape.</summary>
    public IEnumerable<string> RenderMembers(string body = "{ {0} }") =>
    [
        Members,
        "private void Hook() { timer.Elapsed += HandleElapsed; Service.Changed += HandleChanged; }",
        .. Methods.Select(method => method.Render(body)),
    ];

    public SourceFile ToSource(IEnumerable<string> members, string? renderTree = null) =>
        TestComponentSources.CreateInteractiveComponent(Name, renderTree ?? TestComponentSources.ButtonRenderTree, string.Join("\n\n", members));

    public override string ToString() => string.Join("\n", Methods.Select(static method => method.Render()));
}
