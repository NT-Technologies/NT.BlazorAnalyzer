using System.Collections.Immutable;

namespace NT.BlazorAnalyzer.Support;

/// <summary>A generated method: its declaration up to the body, and its statements.</summary>
internal sealed record Method(string Name, string Signature, ImmutableArray<string> Statements)
{
    /// <summary>The method with its body in the given shape, where <c>{0}</c> stands for the statements.</summary>
    public string Render(string body = "{ {0} }") => $"{Signature}\n{body.Replace("{0}", string.Join("\n", Statements), StringComparison.Ordinal)}";
}
