using Haus.Output;

namespace Haus.Tests.Output;

public sealed class MarkdownTextTests
{
    [Theory]
    [InlineData(
        "Clear them on the [Statistics page](/config/tools/statistics).",
        "Clear them on the Statistics page (/config/tools/statistics)."
    )]
    [InlineData("Select **Remove this folder**.", "Select Remove this folder.")]
    [InlineData(
        "Keep `material_symbols` and [brackets] as they are.",
        "Keep `material_symbols` and [brackets] as they are."
    )]
    public void To_plain_rewrites_links_and_drops_bold(string markdown, string expected) =>
        Assert.Equal(expected, MarkdownText.ToPlain(markdown));
}
