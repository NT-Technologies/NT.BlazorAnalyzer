using NT.BlazorAnalyzer.BlazorErrorHandlingAnalyzerTests;
using NT.BlazorAnalyzer.BlazorErrorHandlingCodeFixProviderTests;
using NT.BlazorAnalyzer.RazorMarkupAnalyzerTests;
using SharpFuzz;

// Runs one target under libFuzzer: <project> <target>. With --list, or no known target, prints the targets one per line.
var targets = new Dictionary<string, ReadOnlySpanAction>
{
    ["razor_markup"] = AnalyzeFuzzTests.RazorMarkup,
    ["analyzer_source"] = AnalyzersFuzzTests.Source,
    ["code_fix"] = RegisterCodeFixesFuzzTests.EveryOfferedFix,
};

if (args is not [var name] || !targets.TryGetValue(name, out var target))
{
    Console.WriteLine(string.Join(Environment.NewLine, targets.Keys));
    return args is ["--list"] ? 0 : 2;
}

// Tests/fuzz.cs sets FUZZ_PROGRESS to show progress: report the inputs run so far on stderr, four times a second.
long runs = 0;
using var progress = Environment.GetEnvironmentVariable("FUZZ_PROGRESS") is null ? null : new Timer(_ => Console.Error.WriteLine($"fuzz-progress {Interlocked.Read(ref runs)}"), null, 0, 250);
Fuzzer.LibFuzzer.Run(data =>
{
    Interlocked.Increment(ref runs);
    target(data);
});
return 0;
