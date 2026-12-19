using System.Text.RegularExpressions;

namespace Haus.Output;

/// <summary>Turns the Markdown in Home Assistant's translated texts into plain terminal text.</summary>
public static partial class MarkdownText
{
    [GeneratedRegex(@"\[([^\]]+)\]\(([^)\s]+)\)")]
    private static partial Regex Link();

    [GeneratedRegex(@"\*\*([^*]+)\*\*")]
    private static partial Regex Bold();

    public static string ToPlain(string markdown) =>
        Bold().Replace(Link().Replace(markdown, "$1 ($2)"), "$1");
}
