# Test Project Guidelines

These instructions apply to work under `Tests/*`. `docs/rules/` says what each rule reports and is the specification the tests prove; this file holds the rules for writing the tests.

## Test Projects

A test's kind decides its project, named `NT.BlazorAnalyzer_{Kind}`. Each project covers both the analyzer and the code fixes, which ship in one package.

| Project | Holds |
| --- | --- |
| `NT.BlazorAnalyzer_Tests` | Example-based tests: analyzers, code fixes, the Razor markup parser, settings, severities and presets, determinism, and the package layout |
| `NT.BlazorAnalyzer_PropertyTests` | CsCheck property tests |
| `NT.BlazorAnalyzer_FuzzTests` | SharpFuzz targets. A console app, not an xUnit project, run on a schedule |

- The property and fuzz projects compile the harnesses and component sources in `NT.BlazorAnalyzer_Tests/Support/` as links, so there is one copy of each. The harness asserts with AwesomeAssertions, which is why the fuzz project references it.
- `NT.BlazorAnalyzer/Properties/InternalsVisibleTo.cs` lists every test project.
- `ci.yml` passes `--coverage` to every test project in the solution, so each one references `Microsoft.Testing.Extensions.CodeCoverage`.

Two checks live outside the test projects:

- `test-analyzer-package.ps1` installs a packed `.nupkg` into a real Razor project on every supported framework. Run it when packaging, `build/` assets, or the supported Roslyn version change.
- `corpus/Invoke-CorpusRun.ps1` compares diagnostics on real applications before and after a change. Run it when a heuristic changes, and label new diagnostics with `corpus/labeling-rubric.md`.

## Frameworks & Libraries

- **Runner:** xUnit v3 on Microsoft Testing Platform (`xunit.v3.mtp-v2`), never VSTest. `global.json` makes `dotnet test` use MTP, and `UseMicrosoftTestingPlatformRunner` in the project file makes the test executable run on MTP when started directly, so MTP options work both ways.
- **Assertions:** `AwesomeAssertions`, not xUnit `Assert`. A predicate passed to `Contain`, `NotContain` or `ContainSingle` is an expression tree, so write `x.Id == "A" || x.Id == "B"` rather than `x.Id is "A" or "B"`.
- Do not add a mocking or test-data library: the inputs are source text and the outputs are diagnostics, so there is nothing to mock.
- **Property tests:** `CsCheck`, called inside ordinary xUnit tests.
- **Fuzzing:** `SharpFuzz` with the libFuzzer engine.
- No production project references a test package.

## Testing Analyzers

- Run analyzers through `AnalyzerTestHarness.GetDiagnosticsAsync`. It runs both analyzers together and fails on `AD0001`. Roslyn turns an analyzer exception into an `AD0001` diagnostic instead of throwing it, so a test that runs an analyzer any other way must check for `AD0001` itself, or a crash looks like a clean result.
- Run code fixes through `CodeFixTestHarness`. Check the resulting code, and that it compiles (`GetCompilationErrorsAfterFixAsync`).
- When only the rule IDs matter, use `AnalyzerTestHarness.GetRuleIdsAsync`.
- Build components with `TestComponentSources`, or write the generated C# that Razor produces. When the behavior depends on markup, pass the `.razor` text as an additional file too. Only `test-analyzer-package.ps1` runs the real Razor compiler, so keep handwritten render trees in the shape it generates.
- Each rule has tests for what it reports, for the closest code it must not report, for where the diagnostic is placed, and for its code fix when it has one. A false positive is as much a bug as a missed report.
- Assert rule IDs and locations, not message text, unless the message is what the test is about.
- Test through the harness first. Use `AnalyzerWhiteBoxTestHarness`, which calls private methods by reflection, only for a branch that no source text can isolate.
- A new or changed rule, default, or setting updates its tests, its page in `docs/rules/`, and `AnalyzerReleases.Unshipped.md` when the rule's ID, category, or severity changes.

## Property & Fuzz Testing

Whenever you write tests, look for a property or fuzz check to add, and add it where it makes sense:

- **A property check (CsCheck)** wherever a rule holds over a range of inputs, not only for the examples.
- **A fuzz target (SharpFuzz)** wherever code reads text a user can type: Razor markup, C# source that may be half-written, and code a fix rewrites.
- Skip it when no rule can be stated beyond the examples. A property that repeats the example tests with random values, or recomputes the result the way the implementation does, proves nothing more.

Property and fuzz tests follow the same rule as every other test (Test Style & Quality): each states one claim, asserts it exactly, and fails when the code breaks it.

Both run the analyzer many times. `PlatformReferences` loads the metadata references once and shares them; loading them per run took about 170 of the 185 ms a small run needed. `RazorMarkupAnalyzer.Analyze` needs no compilation, so call it directly when the claim is about markup.

### Property-based (CsCheck), in `NT.BlazorAnalyzer_PropertyTests`

The claims proved today. Extend the matching file when a rule, setting or fix changes:

| Code | Claim | File |
| --- | --- | --- |
| Markup parser | Every reported location covers exactly the name it reports, also in broken markup | `RazorMarkupAnalyzerTests/Analyze` |
| Markup parser | `<ErrorBoundary>` around any well-formed markup leaves nothing uncovered | `RazorMarkupAnalyzerTests/Analyze` |
| Markup parser | A comment between two elements changes nothing but positions, and fragments side by side report the roots of each in turn | `RazorMarkupAnalyzerTests/Analyze` |
| Analyzers | The order of members and files, concurrency, comments and line breaks do not change the diagnostics, also for components that render each other in a cycle | `BlazorErrorHandlingAnalyzerTests/Invariance` |
| Analyzers | A catch that reports the exception silences every unhandled-failure rule, and an `ErrorBoundary` the boundary rules, for any method body | `BlazorErrorHandlingAnalyzerTests/Containment` |
| Settings | A list setting reads the same however its items are spaced. Strict mode only adds diagnostics, and a safe type only removes them | `AnalyzerSettingsTests/Create` |
| Code fixes | An offered fix compiles, keeps every comment and directive, and clears its diagnostic | `BlazorErrorHandlingCodeFixProviderTests/RegisterCodeFixes` |

- `Support/Component.cs` generates components whose methods mix every kind of work the rules judge. `Support/Markup.cs` generates Razor markup. Add a new kind of statement or tag there, so that every property covers it.
- Build generators from `Gen` that produce only inputs satisfying the claim's preconditions, such as balanced tags. Do not filter heavily after generating, because CsCheck then rarely reaches the case that fails. Generate structure (nested tags, attributes, method bodies), not random characters; random characters are the fuzzer's job. After changing a generator, check that it still produces the case the claim is about: a property over inputs that never reach the code passes whatever the code does.
- Assert inside the `Sample` callback, or `SampleAsync` when it calls a harness, so a failure shrinks to a minimal input.
- Compare diagnostics by ID, path, and span. For claims about reordered or renamed input, map the expected positions; do not drop them from the comparison.
- Compare two runs of the analyzer (before and after a change that must not matter), or check a fact visible in the input. Do not write a second analyzer in the test to compute the expected result.
- Keep CsCheck's default of 100 iterations for whole-analyzer properties, so the suite stays fast. The markup properties take microseconds per case, so they run 2000. If a property is slow, make each case cheaper first.
- When CsCheck reports a failing seed, fix the bug and add the shrunken input as an ordinary test in `NT.BlazorAnalyzer_Tests`. Keep the input rather than the seed: a seed produces a different input as soon as the generator changes.

### Coverage-guided (SharpFuzz), in `NT.BlazorAnalyzer_FuzzTests`, on a schedule

| Target | Input | Finding |
| --- | --- | --- |
| `razor_markup` | Bytes as `.razor` text, through `RazorMarkupAnalyzer.Analyze`, and `FindClosingTag` for the boundary it finds | Any exception, or a location outside the text |
| `analyzer_source` | Bytes as a component's C# source, through both analyzers | `AD0001`, or any exception |
| `code_fix` | Bytes as C# source, through every fix offered for what the analyzers report | Any exception. Offering no fix is fine |

- Every target also treats a hang (an input that runs longer than 10 seconds) as a finding. The analyzer runs on each keystroke in an IDE, so invalid and half-written input is normal input.
- Decode the input as UTF-8 text. Run analyzers with `concurrentAnalysis: false`, because libFuzzer needs the same input to take the same path each time.
- Fuzz our code, not the libraries it calls. SharpFuzz instruments only `NT.BlazorAnalyzer.dll` and `NT.BlazorAnalyzer.CodeFixes.dll`. Roslyn stays uninstrumented and is not a target of its own.
- `Program` maps each target name to its `ReadOnlySpanAction` and runs the one named by the argument under `Fuzzer.LibFuzzer.Run`. `--list` prints the names.
- The seed corpus is in `Corpus/<target>/`: component markup and source. C# seeds end in `.cs.txt`, so the project does not compile them. `fuzz.dict` is a libFuzzer dictionary of the names and structure the code looks for (`@code {`, `@onclick`, `@bind-Value`, `ErrorBoundary`, `ErrorContent`, `OnInitializedAsync`, `InvokeAsync`), so that mutated inputs get past the parser. Both are copied to the output.
- `Tests/fuzz.cs` is a C# file-based app that runs on Windows and Linux: `dotnet run Tests/fuzz.cs -- [options]`. It publishes the fuzz project, instruments the two assemblies, and fuzzes every target at once, each in its own libFuzzer process with a new random seed.
  - `--runs N` or `--seconds S` sets the budget per target (10000 inputs by default; `--seconds` wins), `--seed N` repeats a run, and `--loop` repeats until stopped.
  - The first crash or hang stops the others and prints its log. The failing input and log are kept in `artifacts/fuzz/<target>/<time>-seed<seed>/`, or under `FUZZ_DIR` when it is set. Everything else goes in a temporary folder that is deleted when the run ends.
  - It needs `sharpfuzz` (the `SharpFuzz.CommandLine` tool) and `libfuzzer-dotnet` on the `PATH`.
- `fuzz.yml` runs it as a scheduled CI job with a time budget, not on pull requests, and uploads the findings. It pins both tool versions and the `libfuzzer-dotnet` checksum.
- Every crash input becomes a regression test in `NT.BlazorAnalyzer_Tests`, reduced to the smallest text that still fails, before the fix lands.

## Test Style & Quality

- Follow Arrange, Act, Assert with explicit comments. Omit `// Arrange` when there is nothing to arrange. A check that a fixture is valid before the Act (for example that the source compiles) belongs to Arrange. Use `// Act & Assert` only for a list of one-line calls to a helper, or a loop that checks each variant.
- Each test asserts a single behavior or outcome.
- Each test proves something about the code: it states the claim it checks, asserts that claim exactly, and fails when the code breaks it. A test that would pass whatever the code does proves nothing; fix it or remove it. "Does not report" tests are the usual case: a component the analyzer never looked at also reports nothing. Pair each one with a near-identical source that does report, in a `[Theory]` when that is natural.
- When a test's power is in doubt, especially with generated inputs, break the code once (a mutation) and confirm the test fails.
- Keep each test readable on its own. The source under analysis belongs in the test, as a raw string literal, so the reader sees what is analyzed. Repeated setup is fine; do not extract a helper only to remove repetition.
- Extract a helper only for machinery the test does not care about (compilations, metadata references, workspaces). Name it for exactly what it does, keep the Act call in the test, and return what the test asserts on instead of asserting inside the helper. The harness's `AD0001` check is the one exception.
- When tests differ only in the component's members, write one `[Theory]` with a row per component: the component name says what the row shows, and its members follow as a raw string. Keep separate tests when they prove different claims, or when a row would need several sources.
- Name test methods `[State]_[ExpectedBehavior]`, for example `CatchCallingILoggerScopeWithoutException_StillReportsNtba0008`.
- Every test is independent: it passes alone, in any order, and in parallel with the others. Keep xUnit collection parallelism enabled.
- Analysis never touches the disk or network. Only the package test does; it uses a unique temporary folder and deletes it in a `finally` block.

## File Organization

1. Create a folder for the production class under test, named `{Class}Tests` (`RazorMarkupAnalyzerTests/` tests `RazorMarkupAnalyzer`). `PackageTests/` covers the NuGet package. Harnesses and shared component sources go in `Support/`.
2. Create a separate test file per method or behavior. For the analyzers, that is one file per rule (`BlazorErrorHandlingAnalyzerTests/Ntba0003.Tests.cs`), and one per behavior that several rules share (`CatchHandling`, `BoundaryCoverage`, `FollowedCalls`, `FailureEvidence`, `RenderMode`, `Determinism`).
3. End the file name with the project's kind: `.Tests.cs`, `.PropertyTests.cs`, or `.FuzzTests.cs`. The class is the file name without dots: `Ntba0003.Tests.cs` holds `Ntba0003Tests`.
4. Add to the file that already covers the behavior before creating a new one.
5. The namespace is `NT.BlazorAnalyzer` plus the folder: `NT.BlazorAnalyzer.RazorMarkupAnalyzerTests`.
6. In a class, put constants first, then the tests, then helper methods. A helper used by one class stays in its file. One shared by a folder gets a file there (`BackgroundFailureAnalyzerTests/Worker.cs`), and one shared more widely goes in `Support/`.

## Coverage & Bug Reporting

- Target high coverage of rule decisions, edge cases, and malformed input. CI publishes the coverage report as an artifact.
- Tests are part of the change: update them with any change to a rule, setting, preset, or code fix.
- If you find a bug while writing tests, report it with a description and a potential fix.

## Validation

- While iterating, run one class: `dotnet test --project Tests/NT.BlazorAnalyzer_Tests/NT.BlazorAnalyzer_Tests.csproj --filter-class NT.BlazorAnalyzer.RazorMarkupAnalyzerTests.AnalyzeTests`. To run a whole folder, use `--filter-namespace NT.BlazorAnalyzer.RazorMarkupAnalyzerTests`.
- Before finishing, build and then test the solution: `dotnet build NT.BlazorAnalyzer.slnx -c Release`, then `dotnet test --solution NT.BlazorAnalyzer.slnx -c Release --no-build`. The package test packs the existing build output, so build first.
- When a parser, analyzer, or code fix changes, also run its fuzz targets briefly with `--seconds 60`.
- If a validation command cannot be run, say so in the final response.
