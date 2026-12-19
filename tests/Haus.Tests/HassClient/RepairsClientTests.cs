using System.Net;
using System.Text.Json;
using Haus.HassClient;

namespace Haus.Tests.HassClient;

public sealed class RepairsClientTests
{
    private const string Prefix = "component.spook.issues.unused_custom_integrations.fix_flow";

    private static readonly Dictionary<string, string> Translations = new()
    {
        [$"{Prefix}.step.init.description"] = "{integration} is installed, and nothing uses it.",
        [$"{Prefix}.step.init.menu_options.remove"] = "Remove it",
        [$"{Prefix}.step.init.menu_options.ignore"] = "Keep it",
        [$"{Prefix}.abort.manage"] = "Uninstall {integration} on [its page](/marketplace/{id}).",
    };

    private static readonly RepairIssue Issue = new(
        IssueId: "unused_custom_integrations_material_symbols",
        Domain: "spook",
        Created: null,
        Ignored: false,
        DismissedVersion: null,
        IsFixable: true,
        IssueDomain: null,
        Severity: "warning",
        BreaksInHaVersion: null,
        LearnMoreUrl: null,
        TranslationKey: "unused_custom_integrations",
        TranslationPlaceholders: JsonSerializer.SerializeToElement(
            new { integration = "Material Symbols", id = "1" }
        )
    );

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static RepairsClient Client(string stepJson, Dictionary<string, string>? translations)
    {
        var ws = InterfaceFake<IHassWebSocketClient>.Create(
            new()
            {
                [nameof(IHassWebSocketClient.GetTranslationsAsync)] = _ =>
                    Task.FromResult<IReadOnlyDictionary<string, string>>(
                        translations ?? new Dictionary<string, string>()
                    ),
            }
        );
        var rest = new HassApiClient(
            new StubTokenProvider(),
            new StubHttpHandler(HttpStatusCode.OK, stepJson)
        );
        return new RepairsClient(ws, rest);
    }

    [Fact]
    public async Task Start_fix_labels_the_menu_options_and_translates_the_description()
    {
        var client = Client(
            """{"flow_id":"f1","type":"menu","step_id":"init","menu_options":["remove","ignore"]}""",
            Translations
        );

        var step = await client.StartFixAsync(Issue, Ct);

        Assert.Equal("Material Symbols is installed, and nothing uses it.", step.Description);
        Assert.Equal(
            """{"remove":"Remove it","ignore":"Keep it"}""",
            step.MenuOptions?.GetRawText()
        );
    }

    [Fact]
    public async Task Abort_reason_is_translated_with_the_step_placeholders_over_the_issue_ones()
    {
        var client = Client(
            """{"flow_id":"f1","type":"abort","reason":"manage","description_placeholders":{"id":"42"}}""",
            Translations
        );

        var step = await client.SubmitFixAsync(Issue, "f1", new { next_step_id = "manage" }, Ct);

        Assert.Equal(
            "Uninstall Material Symbols on [its page](/marketplace/42).",
            step.Description
        );
    }

    [Fact]
    public async Task Without_translations_the_step_is_left_as_Home_Assistant_sent_it()
    {
        var client = Client(
            """{"flow_id":"f1","type":"menu","step_id":"init","menu_options":["remove"]}""",
            translations: null
        );

        var step = await client.StartFixAsync(Issue, Ct);

        Assert.Null(step.Description);
        Assert.Equal("""["remove"]""", step.MenuOptions?.GetRawText());
    }
}
