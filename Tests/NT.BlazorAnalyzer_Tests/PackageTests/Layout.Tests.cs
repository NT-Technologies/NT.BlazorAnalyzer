using System.Diagnostics;
using System.IO.Compression;

namespace NT.BlazorAnalyzer.PackageTests;

public sealed class LayoutTests
{
    [Fact]
    public async Task PackedNuGet_UsesAnalyzerPackageLayout()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var repositoryRoot = FindRepositoryRoot();
        var buildConfiguration = FindCurrentBuildConfiguration();
        var projectPath = Path.Combine(repositoryRoot, "NT.BlazorAnalyzer", "NT.BlazorAnalyzer.csproj");
        var outputDirectory = Path.Combine(Path.GetTempPath(), "nt-blazoranalyzer-pack-smoke", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outputDirectory);

        try
        {
            var processStartInfo = new ProcessStartInfo("dotnet")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = repositoryRoot
            };
            processStartInfo.ArgumentList.Add("pack");
            processStartInfo.ArgumentList.Add(projectPath);
            processStartInfo.ArgumentList.Add("-c");
            processStartInfo.ArgumentList.Add(buildConfiguration);
            processStartInfo.ArgumentList.Add("--no-build");
            processStartInfo.ArgumentList.Add("--no-restore");
            processStartInfo.ArgumentList.Add("-o");
            processStartInfo.ArgumentList.Add(outputDirectory);

            // Act
            using var process = Process.Start(processStartInfo);
            process.Should().NotBeNull();

            var standardOutput = process!.StandardOutput.ReadToEndAsync(cancellationToken);
            var standardError = process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);

            // Assert
            process.ExitCode.Should().Be(
                0,
                $"dotnet pack failed with exit code {process.ExitCode}.{Environment.NewLine}stdout:{Environment.NewLine}{await standardOutput}{Environment.NewLine}stderr:{Environment.NewLine}{await standardError}");

            var packagePath = Directory.GetFiles(outputDirectory, "NT.BlazorAnalyzer.*.nupkg")
                .Single(static path => !path.EndsWith(".snupkg", StringComparison.OrdinalIgnoreCase));

            using var package = ZipFile.OpenRead(packagePath);
            var packageEntries = package.Entries.Select(static entry => entry.FullName).ToArray();

            packageEntries.Should().Contain(entry => entry.Equals("analyzers/dotnet/cs/NT.BlazorAnalyzer.dll", StringComparison.OrdinalIgnoreCase));
            packageEntries.Should().Contain(entry => entry.Equals("analyzers/dotnet/cs/NT.BlazorAnalyzer.CodeFixes.dll", StringComparison.OrdinalIgnoreCase));
            packageEntries.Where(static entry => entry.StartsWith("analyzers/", StringComparison.OrdinalIgnoreCase)).Should().AllSatisfy(
                static entry => entry.Should().StartWithEquivalentOf("analyzers/dotnet/cs/NT.BlazorAnalyzer."));
            packageEntries.Should().NotContain(static entry => entry.StartsWith("lib/", StringComparison.OrdinalIgnoreCase));
            packageEntries.Should().Contain(entry => entry.Equals("README.md", StringComparison.OrdinalIgnoreCase));
            packageEntries.Should().Contain(entry => entry.Equals("Logo.png", StringComparison.OrdinalIgnoreCase));
            packageEntries.Should().Contain(entry => entry.Equals("build/NT.BlazorAnalyzer.targets", StringComparison.OrdinalIgnoreCase));
            packageEntries.Should().Contain(entry => entry.Equals("build/NT.BlazorAnalyzer.strict.globalconfig", StringComparison.OrdinalIgnoreCase));

            var manifestEntry = package.Entries.Should().ContainSingle(static entry => entry.FullName.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase)).Subject;
            using var manifestReader = new StreamReader(manifestEntry.Open());
            var manifest = await manifestReader.ReadToEndAsync(cancellationToken);
            manifest.Should().Contain("<developmentDependency>true</developmentDependency>");
        }
        finally
        {
            if (Directory.Exists(outputDirectory))
            {
                Directory.Delete(outputDirectory, recursive: true);
            }
        }
    }

    private static string FindRepositoryRoot()
    {
        var currentDirectory = new DirectoryInfo(AppContext.BaseDirectory);
        while (currentDirectory is not null)
        {
            if (File.Exists(Path.Combine(currentDirectory.FullName, "NT.BlazorAnalyzer.slnx")))
            {
                return currentDirectory.FullName;
            }

            currentDirectory = currentDirectory.Parent;
        }

        throw new InvalidOperationException("Could not locate the repository root.");
    }

    private static string FindCurrentBuildConfiguration()
    {
        var currentDirectory = new DirectoryInfo(AppContext.BaseDirectory);
        while (currentDirectory?.Parent is not null)
        {
            if (string.Equals(currentDirectory.Parent.Name, "bin", StringComparison.OrdinalIgnoreCase))
            {
                return currentDirectory.Name;
            }

            currentDirectory = currentDirectory.Parent;
        }

        throw new InvalidOperationException($"Could not determine the current build configuration from '{AppContext.BaseDirectory}'.");
    }
}
