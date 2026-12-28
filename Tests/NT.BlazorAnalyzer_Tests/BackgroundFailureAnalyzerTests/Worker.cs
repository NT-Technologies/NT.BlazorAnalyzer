using Microsoft.CodeAnalysis;
using NT.BlazorAnalyzer.Support;

namespace NT.BlazorAnalyzer.BackgroundFailureAnalyzerTests;

/// <summary>An interactive component whose service fails, with the members under test added to it.</summary>
internal static class Worker
{
    public const string Members = """
        private DataService Service { get; } = new();

        private async global::System.Threading.Tasks.Task UnsafeAsync() => await Service.LoadAsync();

        private async global::System.Threading.Tasks.Task SafeAsync()
        {
            try
            {
                await Service.LoadAsync();
            }
            catch (global::System.Exception exception)
            {
                await DispatchExceptionAsync(exception);
            }
        }

        public sealed class DataService
        {
            public global::System.Threading.Tasks.Task LoadAsync() => new global::System.Net.Http.HttpClient().GetStringAsync("https://example.test/data");

            public void Load() => new global::System.Net.Http.HttpClient().GetStringAsync("https://example.test/data").Wait();

            public event global::System.EventHandler? Changed;
        }
        """;

    public static SourceFile Create(string members) =>
        TestComponentSources.CreateInteractiveComponent(
            componentName: "Worker",
            renderTreeStatements: TestComponentSources.EmptyRenderTree,
            razorMethods: Members + Environment.NewLine + members);

    public static Task<IReadOnlyList<Diagnostic>> GetDiagnosticsAsync(string members) =>
        AnalyzerTestHarness.GetDiagnosticsAsync(Create(members));
}
