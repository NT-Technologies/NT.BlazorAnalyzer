using Microsoft.CodeAnalysis;
using NT.BlazorAnalyzer.Support;

namespace NT.BlazorAnalyzer.BlazorErrorHandlingAnalyzerTests;

public sealed class FollowedCallsTests
{
    private const string HttpCall = "new global::System.Net.Http.HttpClient().GetStringAsync(\"https://example.test\")";

    [Theory]
    [InlineData("public async global::System.Threading.Tasks.Task<bool> IsEnabledAsync() => (await External.FetchAsync()).Length > 0;", false)]
    [InlineData("public global::System.Threading.Tasks.Task<bool> IsEnabledAsync() => throw new global::System.InvalidOperationException(\"Only during static rendering.\");", false)]
    [InlineData("public async global::System.Threading.Tasks.Task<bool> IsEnabledAsync() => (await Http.GetStringAsync(\"flags\")).Length > 0;", true)]
    public async Task CallIntoProjectCode_IsJudgedByWhatTheCalleeDoes(string implementation, bool expectsNtba0003)
    {
        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            [
                TestComponentSources.CreateInteractiveComponent(
                    componentName: "FeatureGate",
                    renderTreeStatements: TestComponentSources.EmptyRenderTree,
                    razorMethods: """
                        private global::TestComponents.IFeatureService Features { get; } = new global::TestComponents.FeatureService();

                        protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
                        {
                            var enabled = await Features.IsEnabledAsync();
                        }
                        """),
                new SourceFile("Services/FeatureService.cs", $$"""
                    namespace TestComponents;

                    public interface IFeatureService
                    {
                        global::System.Threading.Tasks.Task<bool> IsEnabledAsync();
                    }

                    public interface IExternalClient
                    {
                        global::System.Threading.Tasks.Task<string> FetchAsync();
                    }

                    public sealed class FeatureService : IFeatureService
                    {
                        private IExternalClient External { get; } = null!;
                        private global::System.Net.Http.HttpClient Http { get; } = new();

                        {{implementation}}
                    }
                    """)
            ]);

        // Assert
        diagnostics.Any(static diagnostic => diagnostic.Id == "NTBA0003").Should().Be(expectsNtba0003);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task InterfaceWithSeveralImplementations_IsNotFollowedAndFallsBackToNaming(bool hasSecondImplementation, bool expectsNtba0003)
    {
        // Arrange
        var second = hasSecondImplementation
            ? "public sealed class OrderServiceB : IOrderService { public global::System.Threading.Tasks.Task LoadAsync() => global::System.Threading.Tasks.Task.CompletedTask; }"
            : string.Empty;

        // Act
        var reported = await FollowsToIoAsync(
            "private global::TestComponents.IOrderService Svc { get; } = null!;",
            "await Svc.LoadAsync();",
            $$"""
            public interface IOrderService { global::System.Threading.Tasks.Task LoadAsync(); }
            public sealed class OrderServiceA : IOrderService { public global::System.Threading.Tasks.Task LoadAsync() => global::System.Threading.Tasks.Task.CompletedTask; }
            {{second}}
            """);

        // Assert
        reported.Should().Be(expectsNtba0003);
    }

    [Theory]
    [InlineData("IRepo<Foo>", "IRepo<T>", "FooRepo : IRepo<Foo>", "global::System.Threading.Tasks.Task.CompletedTask", false)]
    [InlineData("IFeed", "IFeed", "FeedImpl : IFeed", "{HTTP}", true)]
    [InlineData("IFeed", "IFeed", "FeedImpl : IFeed", "global::System.Threading.Tasks.Task.CompletedTask", false)]
    public async Task InterfaceWithSingleImplementation_IsFollowedAndJudgedByItsBody(string fieldType, string interfaceDeclaration, string implementation, string body, bool expectsNtba0003)
    {
        // Act
        var reported = await FollowsToIoAsync(
            $"private global::TestComponents.{fieldType} Svc {{ get; }} = null!;",
            "await Svc.LoadAsync();",
            $$"""
            public sealed class Foo { }
            public interface {{interfaceDeclaration}} { global::System.Threading.Tasks.Task LoadAsync(); }
            public sealed class {{implementation}} { public global::System.Threading.Tasks.Task LoadAsync() => {{body.Replace("{HTTP}", HttpCall)}}; }
            """);

        // Assert
        reported.Should().Be(expectsNtba0003);
    }

    [Fact]
    public async Task GenericInterfaceImplementedByClosedClass_IsFollowed()
    {
        // Act
        var reported = await FollowsToIoAsync(
            "private global::TestComponents.IRepo<global::TestComponents.Foo> Svc { get; } = null!;",
            "await Svc.LoadAsync();",
            $$"""
            public sealed class Foo { }
            public interface IRepo<T> { global::System.Threading.Tasks.Task LoadAsync(); }
            public sealed class FooRepo : IRepo<Foo> { public global::System.Threading.Tasks.Task LoadAsync() => {{HttpCall}}; }
            """);

        // Assert
        reported.Should().BeTrue();
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task LocalFunctionCall_IsJudgedByTheLocalFunctionBody(bool localFunctionDoesIo, bool expectsNtba0003)
    {
        // Arrange
        var body = localFunctionDoesIo ? $"await {HttpCall};" : "await global::System.Threading.Tasks.Task.CompletedTask;";

        // Act
        var reported = await FollowsToIoAsync(
            string.Empty,
            $$"""
            async global::System.Threading.Tasks.Task FetchAsync()
            {
                {{body}}
            }

            await FetchAsync();
            """,
            "public sealed class Unused { }");

        // Assert
        reported.Should().Be(expectsNtba0003);
    }

    [Theory]
    [InlineData("abstract", false)]
    [InlineData("concrete", true)]
    public async Task AbstractMethodWithoutBody_IsNotFollowedThroughAnOverride(string callTarget, bool expectsNtba0003)
    {
        // Act
        var reported = await FollowsToIoAsync(
            callTarget == "abstract"
                ? "private global::TestComponents.OrderBase Svc { get; } = null!;"
                : "private global::TestComponents.OrderImpl Svc { get; } = null!;",
            "await Svc.RunAsync();",
            $$"""
            public abstract class OrderBase { public abstract global::System.Threading.Tasks.Task RunAsync(); }
            public sealed class OrderImpl : OrderBase { public override async global::System.Threading.Tasks.Task RunAsync() => await {{HttpCall}}; }
            """);

        // Assert
        reported.Should().Be(expectsNtba0003);
    }

    [Theory]
    [InlineData("none", false)]
    [InlineData("Alpha", true)]
    [InlineData("Beta", false)]
    public async Task MutuallyRecursiveProjectClasses_TerminateWithAStableOneLevelVerdict(string ioIn, bool expectsNtba0003)
    {
        // Arrange
        var io = $"await {HttpCall};";
        var sources = new[]
        {
            TestComponentSources.CreateInteractiveComponent("Loader", TestComponentSources.EmptyRenderTree, """
                private global::TestComponents.Alpha Svc { get; } = new();

                protected override async global::System.Threading.Tasks.Task OnInitializedAsync() => await Svc.PingAsync();
                """),
            new SourceFile("Services/Pair.cs", $$"""
                namespace TestComponents;

                public sealed class Alpha
                {
                    public Beta? Other { get; set; }
                    public async global::System.Threading.Tasks.Task PingAsync()
                    {
                        if (Other is not null) { await Other.PongAsync(); }
                        {{(ioIn == "Alpha" ? io : string.Empty)}}
                    }
                }

                public sealed class Beta
                {
                    public Alpha? Other { get; set; }
                    public async global::System.Threading.Tasks.Task PongAsync()
                    {
                        if (Other is not null) { await Other.PingAsync(); }
                        {{(ioIn == "Beta" ? io : string.Empty)}}
                    }
                }
                """)
        };

        // Act
        var concurrent = await AnalyzerTestHarness.GetDiagnosticsAsync(sources, concurrentAnalysis: true);
        var serial = await AnalyzerTestHarness.GetDiagnosticsAsync(sources, concurrentAnalysis: false);

        // Assert
        Ids(concurrent).Contains("NTBA0003").Should().Be(expectsNtba0003);
        serial.Select(static d => d.Id).Should().Equal(concurrent.Select(static d => d.Id));
    }

    [Theory]
    [InlineData("Alpha", false)]
    [InlineData("Beta", true)]
    public async Task FollowingStopsAfterOneLevel(string calledType, bool expectsNtba0003)
    {
        // Act
        var reported = await FollowsToIoAsync(
            $"private global::TestComponents.{calledType} Svc {{ get; }} = new();",
            calledType == "Alpha" ? "await Svc.RunAsync();" : "await Svc.FetchAsync();",
            $$"""
            public sealed class Alpha { public async global::System.Threading.Tasks.Task RunAsync() => await new Beta().FetchAsync(); }
            public sealed class Beta { public async global::System.Threading.Tasks.Task FetchAsync() => await {{HttpCall}}; }
            """);

        // Assert
        reported.Should().Be(expectsNtba0003);
    }

    private static HashSet<string> Ids(IEnumerable<Diagnostic> diagnostics) => [.. diagnostics.Select(static diagnostic => diagnostic.Id)];

    private static async Task<bool> FollowsToIoAsync(string members, string statement, string services, IReadOnlyDictionary<string, string>? options = null)
    {
        var ids = await AnalyzerTestHarness.GetRuleIdsAsync(
            $$"""
            {{members}}

            protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
            {
                {{statement}}
            }
            """,
            options,
            new SourceFile("Services/Services.cs", $$"""
                namespace TestComponents;

                {{services}}
                """));
        return ids.Contains("NTBA0003");
    }
}
