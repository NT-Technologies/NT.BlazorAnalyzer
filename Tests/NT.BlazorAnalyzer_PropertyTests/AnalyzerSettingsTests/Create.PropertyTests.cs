using Microsoft.CodeAnalysis.CSharp;

namespace NT.BlazorAnalyzer.AnalyzerSettingsTests;

public sealed class CreatePropertyTests
{
    [Fact]
    public void ListSetting_ReadsTheItemsHoweverTheyAreSpaced()
    {
        var item = Gen.Char.AlphaNumeric.Array[1, 8].Select(static characters => new string(characters));
        var padding = Gen.OneOf("", " ", "  ", "\t");
        var separator = Gen.Select(padding, Gen.OneOf(",", ",,", ", ,"), padding, static (before, commas, after) => before + commas + after);

        Gen.Select(item.Array[0, 5], separator, padding).Sample(static (items, separator, padding) =>
        {
            // Arrange
            var options = new InMemoryAnalyzerConfigOptionsProvider(new Dictionary<string, string> { [AnalyzerSettings.FailureProneTypeSuffixesKey] = padding + string.Join(separator, items) + padding });

            // Act
            var settings = AnalyzerSettings.Create(options, CSharpCompilation.Create("Empty"));

            // Assert
            settings.FailureProneTypeSuffixes.Should().Equal(items);
        });
    }

    [Fact]
    public async Task UnknownAwaitsSetting_OnlyAddsDiagnostics()
    {
        await Component.Any.SampleAsync(static async component =>
        {
            // Arrange
            var source = component.ToSource(component.RenderMembers());

            // Act
            var recommended = await Findings.AnalyzeAsync(source);
            var strict = await Findings.AnalyzeAsync(source, new Dictionary<string, string> { [AnalyzerSettings.UnknownAwaitsAreFailureProneKey] = "true" });

            // Assert
            recommended.Except(strict).Should().BeEmpty();
        });
    }

    [Fact]
    public async Task SafeType_OnlyRemovesDiagnostics()
    {
        await Component.Any.SampleAsync(static async component =>
        {
            // Arrange
            var source = component.ToSource(component.RenderMembers());

            // Act
            var recommended = await Findings.AnalyzeAsync(source);
            var trusting = await Findings.AnalyzeAsync(source, new Dictionary<string, string> { [AnalyzerSettings.SafeTypesKey] = "TestComponents.Generated.IDataService" });

            // Assert
            trusting.Except(recommended).Should().BeEmpty();
        });
    }
}
