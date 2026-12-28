using Microsoft.CodeAnalysis;
using NT.BlazorAnalyzer.Support;

namespace NT.BlazorAnalyzer.BlazorErrorHandlingAnalyzerTests;

public sealed class FailureEvidenceTests
{
    [Theory]
    [InlineData("public sealed class Result { public bool IsSuccess { get; init; } }", false)]
    [InlineData("public interface IResult { bool HasFailed { get; } } public sealed class Result : IResult { public bool HasFailed => false; }", false)]
    [InlineData("public sealed class Result { public bool IsSuccessStatusCode { get; init; } }", true)]
    public async Task AwaitedCallReturningResultType_IsNotFailureProne(string resultType, bool expectsNtba0003)
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Loader",
                renderTreeStatements: TestComponentSources.EmptyRenderTree,
                razorMethods: $$"""
                    private DataService Service { get; } = new();

                    protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
                    {
                        var result = await Service.LoadAsync();
                    }

                    private sealed class DataService
                    {
                        public global::System.Threading.Tasks.Task<Result> LoadAsync() => global::System.Threading.Tasks.Task.FromResult(global::System.Text.Json.JsonSerializer.Deserialize<Result>("{}")!);
                    }

                    {{resultType}}
                    """));

        // Assert
        diagnostics.Any(static diagnostic => diagnostic.Id == "NTBA0003").Should().Be(expectsNtba0003);
    }

    [Theory]
    [InlineData("await Toasts.ShowErrorAsync();", false)]
    [InlineData("await OnLoaded.InvokeAsync();", false)]
    [InlineData("await Notifications.SendAsync();", true)]
    public async Task UiNotificationsAndCallbacks_AreNotFailureProne(string statement, bool expectsNtba0003)
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            [TestComponentSources.CreateInteractiveComponent(
                componentName: "Loader",
                renderTreeStatements: TestComponentSources.EmptyRenderTree,
                razorMethods: $$"""
                    private AppToastService Toasts { get; } = new();
                    private NotificationService Notifications { get; } = new();
                    [global::Microsoft.AspNetCore.Components.Parameter] public global::Microsoft.AspNetCore.Components.EventCallback OnLoaded { get; set; }

                    protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
                    {
                        {{statement}}
                    }

                    private sealed class AppToastService
                    {
                        public global::System.Threading.Tasks.Task ShowErrorAsync() => new global::System.Net.Http.HttpClient().GetStringAsync("https://example.test/toast");
                    }

                    private sealed class NotificationService
                    {
                        public global::System.Threading.Tasks.Task SendAsync() => new global::System.Net.Http.HttpClient().GetStringAsync("https://example.test/notify");
                    }
                    """)],
            globalOptions: new Dictionary<string, string> { ["ntba.unknown_awaits_are_failure_prone"] = "true" });

        // Assert
        diagnostics.Any(static diagnostic => diagnostic.Id == "NTBA0003").Should().Be(expectsNtba0003);
    }

    [Theory]
    [InlineData("confirm", false)]
    [InlineData("history.back", false)]
    [InlineData("toString", false)]
    [InlineData("app.saveDraft", true)]
    public async Task BuiltInBrowserCalls_AreNotFailureProneJsInterop(string identifier, bool expectsNtba0005)
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Editor",
                renderTreeStatements: TestComponentSources.EmptyRenderTree,
                razorMethods: $$"""
                    [global::Microsoft.AspNetCore.Components.Inject] private global::Microsoft.JSInterop.IJSRuntime JS { get; set; } = default!;

                    private async global::System.Threading.Tasks.Task HandleClick()
                    {
                        await JS.InvokeVoidAsync("{{identifier}}");
                    }
                    """));

        // Assert
        diagnostics.Any(static diagnostic => diagnostic.Id == "NTBA0005").Should().Be(expectsNtba0005);
    }

    [Fact]
    public async Task FireAndForgetMemberCall_IsReportedAsUnobservedTaskNotLifecycleFailure()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            TestComponentSources.CreateInteractiveComponent(
                componentName: "Banner",
                renderTreeStatements: TestComponentSources.EmptyRenderTree,
                razorMethods: """
                    private DataService Service { get; } = new();

                    protected override void OnInitialized()
                    {
                        _ = RotateAsync();
                    }

                    private async global::System.Threading.Tasks.Task RotateAsync() => await Service.LoadAsync();

                    private sealed class DataService
                    {
                        public global::System.Threading.Tasks.Task LoadAsync() => new global::System.Net.Http.HttpClient().GetStringAsync("https://example.test/data");
                    }
                    """));

        // Assert
        diagnostics.Should().NotContain(static diagnostic => diagnostic.Id == "NTBA0003");
        diagnostics.Should().Contain(static diagnostic => diagnostic.Id == "NTBA0011");
    }

    [Fact]
    public async Task PeriodicTimerLoop_IsNotFailureProne()
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            [TestComponentSources.CreateInteractiveComponent(
                componentName: "Banner",
                renderTreeStatements: TestComponentSources.EmptyRenderTree,
                razorMethods: """
                    private readonly global::System.Threading.PeriodicTimer _timer = new(global::System.TimeSpan.FromSeconds(5));

                    protected override void OnInitialized() => _ = RotateAsync();

                    private async global::System.Threading.Tasks.Task RotateAsync()
                    {
                        while (await _timer.WaitForNextTickAsync())
                        {
                            await InvokeAsync(StateHasChanged);
                        }
                    }
                    """)],
            globalOptions: new Dictionary<string, string> { ["ntba.unknown_awaits_are_failure_prone"] = "true" });

        // Assert
        diagnostics.Should().NotContain(static diagnostic => diagnostic.Id == "NTBA0003" || diagnostic.Id == "NTBA0011");
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("true", true)]
    public async Task UnknownAwaitedCall_CountsOnlyInStrictMode(string? strict, bool expectsNtba0003)
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            [
                TestComponentSources.CreateInteractiveComponent(
                    componentName: "Loader",
                    renderTreeStatements: TestComponentSources.EmptyRenderTree,
                    razorMethods: """
                        private global::TestComponents.IWidgetFeed Feed { get; } = null!;

                        protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
                        {
                            await Feed.PollAsync();
                        }
                        """),
                new SourceFile("Services/IWidgetFeed.cs", """
                    namespace TestComponents;

                    public interface IWidgetFeed
                    {
                        global::System.Threading.Tasks.Task PollAsync();
                    }
                    """)
            ],
            globalOptions: strict is null ? null : new Dictionary<string, string> { ["ntba.unknown_awaits_are_failure_prone"] = strict });

        // Assert
        diagnostics.Any(static diagnostic => diagnostic.Id == "NTBA0003").Should().Be(expectsNtba0003);
    }

    [Theory]
    [InlineData("using var context = Factory.CreateDbContext();", false)]
    [InlineData("await Context.DisposeAsync();", false)]
    [InlineData("await Context.SaveChangesAsync();", true)]
    public async Task EfCoreContextLifecycle_IsNotDatabaseIo(string statement, bool expectsNtba0003)
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            [
                TestComponentSources.CreateInteractiveComponent(
                    componentName: "Movies",
                    renderTreeStatements: TestComponentSources.EmptyRenderTree,
                    razorMethods: $$"""
                        private global::Microsoft.EntityFrameworkCore.IDbContextFactory Factory { get; } = null!;
                        private global::Microsoft.EntityFrameworkCore.DbContext Context { get; } = null!;

                        protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
                        {
                            {{statement}}
                            await global::System.Threading.Tasks.Task.CompletedTask;
                        }
                        """),
                // Members without bodies stand in for the EF Core package, so they are judged as library APIs.
                new SourceFile("EfCore.cs", """
                    namespace Microsoft.EntityFrameworkCore;

                    public interface IDbContextFactory
                    {
                        DbContext CreateDbContext();
                    }

                    public abstract class DbContext : global::System.IAsyncDisposable, global::System.IDisposable
                    {
                        public abstract global::System.Threading.Tasks.Task<int> SaveChangesAsync();
                        public abstract global::System.Threading.Tasks.ValueTask DisposeAsync();
                        public abstract void Dispose();
                    }
                    """)
            ]);

        // Assert
        diagnostics.Any(static diagnostic => diagnostic.Id == "NTBA0003").Should().Be(expectsNtba0003);
    }

    [Theory]
    [InlineData("_ = global::System.IO.File.ReadAllText(\"a.txt\");", true)]
    [InlineData("await Data.ReadAsync(new byte[1]);", true)]
    [InlineData("await Ms.ReadAsync(new byte[1]);", true)]
    [InlineData("_ = global::System.Text.Json.JsonSerializer.Deserialize<int>(\"1\");", true)]
    [InlineData("_ = await Content.ReadAsStringAsync();", true)]
    [InlineData("_ = await global::System.Net.Http.Json.HttpClientJsonExtensions.GetFromJsonAsync<int>(Http, \"x\");", true)]
    [InlineData("await Context.SaveChangesAsync();", true)]
    [InlineData("await Factory.CreateDbContextAsync();", false)]
    [InlineData("Context.Dispose();", false)]
    [InlineData("Ms.Dispose();", false)]
    public async Task KnownIoApis_CountAsFailureProneExceptContextCreationAndDisposal(string statement, bool expectsNtba0003)
    {
        // Act
        var ids = await AnalyzerTestHarness.GetRuleIdsAsync(
            $$"""
            private global::System.Net.Http.HttpClient Http { get; } = null!;
            private global::System.Net.Http.HttpContent Content { get; } = null!;
            private global::System.IO.Stream Data { get; } = null!;
            private global::System.IO.MemoryStream Ms { get; } = null!;
            private global::Microsoft.EntityFrameworkCore.IDbContextFactory Factory { get; } = null!;
            private global::Microsoft.EntityFrameworkCore.DbContext Context { get; } = null!;

            protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
            {
                {{statement}}
                await global::System.Threading.Tasks.Task.CompletedTask;
            }
            """,
            null,
            new SourceFile("EfCore.cs", """
                namespace Microsoft.EntityFrameworkCore;

                public interface IDbContextFactory
                {
                    global::System.Threading.Tasks.Task<DbContext> CreateDbContextAsync();
                }

                public abstract class DbContext : global::System.IDisposable
                {
                    public abstract global::System.Threading.Tasks.Task<int> SaveChangesAsync();
                    public abstract void Dispose();
                }
                """));

        // Assert
        ids.Contains("NTBA0003").Should().Be(expectsNtba0003);
    }

    [Theory]
    [InlineData("await _loadTask;", null, false)]
    [InlineData("await _loadTask;", "true", true)]
    [InlineData("await global::System.Threading.Tasks.Task.CompletedTask;", "true", false)]
    public async Task AwaitOfStoredTask_IsFailureProneOnlyInStrictMode(string statement, string? strict, bool expectsNtba0003)
    {
        // Act
        var ids = await AnalyzerTestHarness.GetRuleIdsAsync(
            $$"""
            private global::System.Threading.Tasks.Task _loadTask = null!;

            protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
            {
                {{statement}}
            }
            """,
            strict is null ? null : new Dictionary<string, string> { ["ntba.unknown_awaits_are_failure_prone"] = strict });

        // Assert
        ids.Contains("NTBA0003").Should().Be(expectsNtba0003);
    }
}
