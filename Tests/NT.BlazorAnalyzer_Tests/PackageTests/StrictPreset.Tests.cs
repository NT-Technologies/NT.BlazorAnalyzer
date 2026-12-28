using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using NT.BlazorAnalyzer.Support;

namespace NT.BlazorAnalyzer.PackageTests;

public sealed partial class StrictPresetTests
{
    [Fact]
    public void StrictPreset_RaisesBoundaryRulesToWarning_AndEnablesUnknownAwaits_AtLowPriority()
    {
        // Act
        var entries = ReadPresetEntries();

        // Assert
        entries["is_global"].Should().Be("true");
        // A negative level lets the consumer's own .globalconfig and .editorconfig win over the preset.
        entries["global_level"].Should().Be("-1");
        entries["dotnet_diagnostic.NTBA0001.severity"].Should().Be("warning");
        entries["dotnet_diagnostic.NTBA0002.severity"].Should().Be("warning");
        entries["ntba.unknown_awaits_are_failure_prone"].Should().Be("true");
    }

    [Fact]
    public void StrictPreset_ChangesOnlyTheDocumentedRules()
    {
        // Act
        var severityKeys = ReadPresetEntries().Keys.Where(static key => key.StartsWith("dotnet_diagnostic.", StringComparison.Ordinal)).Order().ToArray();

        // Assert
        // "Other rules keep their severities from the table above."
        severityKeys.Should().Equal(["dotnet_diagnostic.NTBA0001.severity", "dotnet_diagnostic.NTBA0002.severity"]);
    }

    [Fact]
    public void Targets_IncludeStrictPreset_OnlyWhenModeIsStrict()
    {
        // Arrange
        var targets = XDocument.Load(Path.Combine(FindBuildDirectory(), "NT.BlazorAnalyzer.targets"));

        // Act
        var includes = targets.Descendants()
            .Where(static element => element.Attribute("Include")?.Value.Contains("NT.BlazorAnalyzer.strict.globalconfig", StringComparison.Ordinal) == true)
            .ToArray();

        // Assert
        var include = includes.Should().ContainSingle().Subject;
        include.Name.LocalName.Should().Be("EditorConfigFiles");
        var condition = (include.Parent?.Attribute("Condition")?.Value).Should().BeOfType<string>().Subject;
        condition.Should().MatchRegex(StrictCondition());
    }

    [Fact]
    public void StrictPreset_ReferencedByTargets_ExistsNextToThem()
    {
        // Act
        var presetExists = File.Exists(Path.Combine(FindBuildDirectory(), "NT.BlazorAnalyzer.strict.globalconfig"));

        // Assert
        presetExists.Should().BeTrue();
    }

    // The preset's ntba.* entries are fed through the harness as global options, which is how an .editorconfig-based
    // consumer receives them. dotnet_diagnostic.*.severity entries cannot be exercised here: severity remapping is
    // applied by the compiler's SyntaxTreeOptionsProvider, which the harness's AnalyzerOptions-only setup does not model.
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task StrictPresetSettings_CountUnknownAwaitedCallsAsFailureProne(bool applyPreset, bool expectsNtba0003)
    {
        // Arrange
        var presetSettings = ReadPresetEntries()
            .Where(static entry => entry.Key.StartsWith("ntba.", StringComparison.Ordinal))
            .ToDictionary(static entry => entry.Key, static entry => entry.Value);

        // Act
        var diagnostics = await AnalyzerTestHarness.GetDiagnosticsAsync(
            [
                TestComponentSources.CreateInteractiveComponent(
                    componentName: "Probe",
                    renderTreeStatements: TestComponentSources.EmptyRenderTree,
                    razorMethods: """
                        // No implementation in the compilation and no operational naming: no evidence of failure.
                        private IHelper Helper { get; } = null!;

                        protected override async global::System.Threading.Tasks.Task OnInitializedAsync()
                        {
                            await Helper.RunAsync();
                        }

                        public interface IHelper
                        {
                            global::System.Threading.Tasks.Task RunAsync();
                        }
                        """)
            ],
            globalOptions: applyPreset ? presetSettings : null);

        // Assert
        diagnostics.Any(static diagnostic => diagnostic.Id == "NTBA0003").Should().Be(expectsNtba0003);
    }

    private static Dictionary<string, string> ReadPresetEntries()
    {
        var entries = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in File.ReadAllLines(Path.Combine(FindBuildDirectory(), "NT.BlazorAnalyzer.strict.globalconfig")))
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed[0] is '#' or ';')
            {
                continue;
            }

            var separator = trimmed.IndexOf('=');
            separator.Should().BePositive("the preset line '{0}' must be a key and a value", trimmed);
            entries[trimmed[..separator].Trim()] = trimmed[(separator + 1)..].Trim();
        }

        return entries;
    }

    // The source file path is a second starting point because the build output may live outside the repository (artifacts output).
    private static string FindBuildDirectory([System.Runtime.CompilerServices.CallerFilePath] string sourcePath = "")
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Path.GetDirectoryName(sourcePath) })
        {
            for (var directory = start is null ? null : new DirectoryInfo(start); directory is not null; directory = directory.Parent)
            {
                if (File.Exists(Path.Combine(directory.FullName, "NT.BlazorAnalyzer.slnx")))
                {
                    return Path.Combine(directory.FullName, "NT.BlazorAnalyzer", "build");
                }
            }
        }

        throw new InvalidOperationException("Could not locate the repository root.");
    }

    [GeneratedRegex(@"^\s*'\$\(NTBlazorAnalyzerMode\)'\s*==\s*'strict'\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex StrictCondition();
}
