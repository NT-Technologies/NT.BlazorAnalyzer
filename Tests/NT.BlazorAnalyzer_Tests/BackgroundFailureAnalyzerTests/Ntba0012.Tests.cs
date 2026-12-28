using NT.BlazorAnalyzer.Support;

namespace NT.BlazorAnalyzer.BackgroundFailureAnalyzerTests;

public sealed class Ntba0012Tests
{
    private const string InjectNavigation = "[global::Microsoft.AspNetCore.Components.Inject] private global::Microsoft.AspNetCore.Components.NavigationManager Nav { get; set; } = default!; ";

    [Theory]
    [InlineData("private readonly global::System.Timers.Timer timer = new(); private void Start() => timer.Elapsed += OnElapsed; private async void OnElapsed(object? sender, global::System.Timers.ElapsedEventArgs args) => await Service.LoadAsync();", true)]
    [InlineData("private readonly global::System.Timers.Timer timer = new(); private void Start() => timer.Elapsed += async (_, _) => await Service.LoadAsync();", true)]
    [InlineData("private void Start() => Service.Changed += (_, _) => Service.Load();", true)]
    [InlineData("private global::System.Threading.Timer? timer; private void Start() => timer = new global::System.Threading.Timer(_ => Service.Load(), null, 0, 1000);", true)]
    [InlineData("private readonly global::System.Timers.Timer timer = new(); private void Start() => timer.Elapsed += OnElapsed; private async void OnElapsed(object? sender, global::System.Timers.ElapsedEventArgs args) { try { await Service.LoadAsync(); } catch (global::System.Exception exception) { await DispatchExceptionAsync(exception); } }", false)]
    [InlineData("private readonly global::System.Timers.Timer timer = new(); private void Start() => timer.Elapsed += (_, _) => InvokeAsync(StateHasChanged);", false)]
    public async Task ExternalCallback_IsReportedOnlyWhenFailuresAreUnhandled(string members, bool expectsDiagnostic)
    {
        // Act
        var diagnostics = await Worker.GetDiagnosticsAsync(members);

        // Assert
        diagnostics.Any(static diagnostic => diagnostic.Id == "NTBA0012").Should().Be(expectsDiagnostic);
    }

    [Theory]
    // NavigationManager raises outside the renderer; the controls show the same body is reported on an application event.
    [InlineData(InjectNavigation + "private void Start() => Nav.LocationChanged += async (_, _) => await Service.LoadAsync();", true)]
    [InlineData("private void Start() => Service.Changed += (_, _) => Service.Load();", true)]
    // EditContext.OnFieldChanged is raised inside component event handlers, so its failures reach the renderer.
    [InlineData("private readonly global::Microsoft.AspNetCore.Components.Forms.EditContext context = new(new object()); private void Start() => context.OnFieldChanged += (_, _) => Service.Load();", false)]
    // Unsubscribing does not register a callback; the += control with the same handler is reported.
    [InlineData("private void Start() => Service.Changed -= OnChanged; private void OnChanged(object? sender, global::System.EventArgs args) => Service.Load();", false)]
    [InlineData("private void Start() => Service.Changed += OnChanged; private void OnChanged(object? sender, global::System.EventArgs args) => Service.Load();", true)]
    // Events declared in the System namespace are framework events and excluded.
    [InlineData("private void Start() => global::System.AppDomain.CurrentDomain.UnhandledException += (_, _) => Service.Load();", false)]
    public async Task EventSubscription_IsReportedOnlyForExternalEventsBeingSubscribed(string members, bool expectsDiagnostic)
    {
        // Act
        var diagnostics = await Worker.GetDiagnosticsAsync(members);

        // Assert
        diagnostics.Any(static diagnostic => diagnostic.Id == "NTBA0012").Should().Be(expectsDiagnostic);
    }

    [Fact]
    public async Task ElapsedHandlerWrappedInExplicitDelegate_IsReported()
    {
        // Act
        var diagnostics = await Worker.GetDiagnosticsAsync(
            "private readonly global::System.Timers.Timer timer = new(); " +
            "private void Start() => timer.Elapsed += new global::System.Timers.ElapsedEventHandler(OnElapsed); " +
            "private async void OnElapsed(object? sender, global::System.Timers.ElapsedEventArgs args) => await Service.LoadAsync();");

        // Assert
        diagnostics.Should().ContainSingle(static diagnostic => diagnostic.Id == "NTBA0012");
    }

    [Fact]
    public async Task EventInAppNamespaceStartingWithSystem_IsAnExternalCallback()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Listener",
                renderTreeStatements: "",
                razorMethods: """
                    private global::Systematic.Events.Bus Bus { get; } = new();

                    private void Start() => Bus.Changed += (_, _) => new global::System.Net.Http.HttpClient().GetStringAsync("https://example.test").Wait();
                    """),
            new SourceFile("Bus.cs", """
                namespace Systematic.Events;

                public sealed class Bus
                {
                    public event global::System.EventHandler? Changed;
                }
                """));

        // Assert
        diagnostics.Should().Contain(static diagnostic => diagnostic.Id == "NTBA0012");
    }

    [Fact]
    public async Task TargetTypedTimerCreation_IsAnExternalCallback()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Poller",
                renderTreeStatements: "",
                razorMethods: """
                    private global::System.Threading.Timer? timer;

                    private void Start() => timer = new(_ => new global::System.Net.Http.HttpClient().GetStringAsync("https://example.test").Wait(), null, 0, 1000);
                    """));

        // Assert
        diagnostics.Should().Contain(static diagnostic => diagnostic.Id == "NTBA0012");
    }
}
