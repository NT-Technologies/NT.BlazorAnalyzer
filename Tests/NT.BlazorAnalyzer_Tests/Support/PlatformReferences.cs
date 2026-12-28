using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace NT.BlazorAnalyzer.Support;

/// <summary>The .NET and ASP.NET Core assemblies the tests run on. Loading them takes most of a small run's time, so every compilation shares them.</summary>
internal static class PlatformReferences
{
    public static readonly ImmutableArray<MetadataReference> All =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(static path => MetadataReference.CreateFromFile(path))
    ];

    public static readonly ImmutableArray<MetadataReference> WithoutLogging =
        All.RemoveAll(static reference => Path.GetFileName(reference.Display!).StartsWith("Microsoft.Extensions.Logging", StringComparison.OrdinalIgnoreCase));
}
