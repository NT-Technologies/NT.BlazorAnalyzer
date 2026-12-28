namespace NT.BlazorAnalyzer.Support;

/// <summary>Generates well-formed Razor markup: balanced tags with attributes, text, comments and code.</summary>
internal static class Markup
{
    /// <summary>Text that would change the result if the parser read it as markup. A comment hides it.</summary>
    public static readonly Gen<string> CommentText =
        Gen.OneOf("<Child>", "</div>", "<ErrorBoundary>", "</ErrorBoundary>", "<ErrorContent>", "@code {", "\"", "'", "{", "<", "@page \"/\"", "\n", " ", "note").Array[0, 6].Select(string.Concat);

    private static readonly Gen<string> Attributes =
        Gen.OneOf("", " @onclick=\"Save\"", " @bind-Value=\"value\"", " class=\"a>b\"", " title='it\"s'", " Items=\"@(items.Where(x => x > 1))\"", " disabled", " @key=\"id\"").Array[0, 2].Select(string.Concat);

    private static readonly Gen<string> Leaf = Gen.OneOf(
        Gen.OneOf("text", " ", "\n", "@value", "@if (a < b) { }", "@if (a<b) { }", "it's"),
        Gen.Select(Gen.OneOf("br", "img", "input"), Attributes, static (name, attributes) => $"<{name}{attributes}>"),
        Gen.Select(Gen.OneOf("p", "Child"), Attributes, static (name, attributes) => $"<{name}{attributes} />"),
        CommentText.Select(static text => $"@* {text} *@"),
        CommentText.Select(static text => $"<!-- {text} -->"));

    /// <summary>One element or component, with any content.</summary>
    public static readonly Gen<string> Element = Node(2);

    /// <summary>Several nodes side by side.</summary>
    public static readonly Gen<string> Content = Gen.OneOf(Leaf, Element).Array[0, 4].Select(string.Concat);

    private static Gen<string> Node(int depth) =>
        Gen.Select(
            Gen.OneOf("div", "button", "Child", "My.Grid", "ErrorBoundary"),
            Attributes,
            (depth == 0 ? Leaf : Gen.OneOf(Leaf, Node(depth - 1))).Array[0, 3],
            static (name, attributes, children) => $"<{name}{attributes}>{string.Concat(children)}</{name}>");
}
