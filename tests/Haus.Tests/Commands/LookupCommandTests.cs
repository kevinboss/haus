using System.Net;
using System.Text.Json;
using Haus.Auth;
using Haus.Commands;
using Haus.HassClient;
using Haus.Tests.HassClient;
using Haus.Tests.Output;
using Microsoft.Extensions.DependencyInjection;

namespace Haus.Tests.Commands;

/// <summary>
/// Each command that looks something up before it acts, run against a fake Home Assistant
/// whose lookups return not found. The fake answers only the lookup, so a command that acts first fails
/// the test with the call it made. The integration tests check each lookup against Home
/// Assistant's real answer once.
/// </summary>
[Collection(nameof(OutputHelperTests))]
public sealed class LookupCommandTests : IDisposable
{
    private const int Failure = 1;
    private const string NotInRegistry = "Entity not found in the registry: light.nope.";

    private readonly TextWriter _originalOut = Console.Out;
    private readonly TextWriter _originalError = Console.Error;
    private readonly StringWriter _out = new() { NewLine = "\n" };
    private readonly StringWriter _error = new() { NewLine = "\n" };

    public LookupCommandTests()
    {
        Console.SetOut(_out);
        Console.SetError(_error);
    }

    public void Dispose()
    {
        Console.SetOut(_originalOut);
        Console.SetError(_originalError);
    }

    private static HttpRequestException Http(HttpStatusCode status) =>
        new(status.ToString(), null, status);

    private static readonly IIntegrationClient NoEntries = InterfaceFake<IIntegrationClient>.Create(
        new()
        {
            [nameof(IIntegrationClient.ListAsync)] = _ =>
                Task.FromResult<IReadOnlyList<ConfigEntry>>([]),
        }
    );

    private static readonly IBackupClient NoBackups = InterfaceFake<IBackupClient>.Create(
        new() { [nameof(IBackupClient.GetAsync)] = _ => Task.FromResult<JsonElement?>(null) }
    );

    private static readonly IEntityRegistryClient EmptyRegistry =
        InterfaceFake<IEntityRegistryClient>.Create(
            new()
            {
                [nameof(IEntityRegistryClient.GetAsync)] = _ =>
                    throw new HassWebSocketException(
                        HassWebSocketException.NotFoundCode,
                        "Entity not found"
                    ),
            }
        );

    private static readonly IStatesClient NoStates = InterfaceFake<IStatesClient>.Create(
        new() { [nameof(IStatesClient.GetAsync)] = _ => throw Http(HttpStatusCode.NotFound) }
    );

    private static readonly IStatesClient YamlScriptState = InterfaceFake<IStatesClient>.Create(
        new()
        {
            [nameof(IStatesClient.GetAsync)] = _ =>
                Task.FromResult(
                    JsonSerializer.Deserialize<JsonElement?>(
                        """{"entity_id":"script.yaml_only","state":"off","attributes":{}}"""
                    )
                ),
        }
    );

    private static readonly IScriptConfigClient NoScripts =
        InterfaceFake<IScriptConfigClient>.Create(
            new()
            {
                [nameof(IScriptConfigClient.ExistsAsync)] = _ => Task.FromResult(false),
                [nameof(IScriptConfigClient.DeleteAsync)] = _ =>
                    throw Http(HttpStatusCode.BadRequest),
            }
        );

    private static IHassClient Hass(
        IIntegrationClient? integration = null,
        IBackupClient? backup = null,
        IEntityRegistryClient? registry = null,
        IStatesClient? states = null,
        IScriptConfigClient? scripts = null
    ) =>
        InterfaceFake<IHassClient>.Create(
            new()
            {
                ["get_" + nameof(IHassClient.Integration)] = _ => integration,
                ["get_" + nameof(IHassClient.Backup)] = _ => backup,
                ["get_" + nameof(IHassClient.EntityRegistry)] = _ => registry,
                ["get_" + nameof(IHassClient.States)] = _ => states,
                ["get_" + nameof(IHassClient.ScriptConfig)] = _ => scripts,
            }
        );

    private async Task<string> FailsAsync(IHassClient hass, params string[] args)
    {
        var auth = InterfaceFake<IAuthService>.Create(
            new() { ["get_" + nameof(IAuthService.IsLoggedIn)] = _ => true }
        );
        var services = new ServiceCollection()
            .AddSingleton(auth)
            .AddSingleton(hass)
            .BuildServiceProvider();

        var exitCode = await Cli.InvokeAsync(CommandTree.Build(services).Parse(args));

        Assert.Equal(Failure, exitCode);
        return string.Join(
            ' ',
            _error.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
        );
    }

    [Theory]
    [InlineData("reconfigure")]
    [InlineData("reload")]
    [InlineData("diagnostics")]
    [InlineData("enable")]
    [InlineData("disable")]
    [InlineData("delete")]
    [InlineData("configure")]
    [InlineData("reauth")]
    public async Task Integration_commands_check_the_config_entry_first(string command) =>
        Assert.Contains(
            "Config entry not found: no_such_entry.",
            await FailsAsync(Hass(integration: NoEntries), "integration", command, "no_such_entry")
        );

    [Fact]
    public async Task Backup_delete_checks_the_backup_first() =>
        Assert.Contains(
            "Backup not found: no_such_backup.",
            await FailsAsync(Hass(backup: NoBackups), "backup", "delete", "no_such_backup")
        );

    [Theory]
    [InlineData(NotInRegistry, "entity", "update", "light.nope", "--name", "x")]
    [InlineData(NotInRegistry, "entity", "enable", "light.nope")]
    [InlineData(NotInRegistry, "entity", "disable", "light.nope")]
    [InlineData(NotInRegistry, "entity", "hide", "light.nope")]
    [InlineData(NotInRegistry, "entity", "show", "light.nope")]
    [InlineData(NotInRegistry, "entity", "delete", "light.nope")]
    [InlineData("Helper not found: input_boolean.nope.", "helper", "get", "input_boolean.nope")]
    [InlineData(
        "Helper not found: input_boolean.nope.",
        "helper",
        "update",
        "input_boolean.nope",
        "--data",
        "{\"name\":\"x\"}"
    )]
    [InlineData("Helper not found: input_boolean.nope.", "helper", "delete", "input_boolean.nope")]
    public async Task Registry_commands_check_the_entity_first(
        string message,
        params string[] args
    ) => Assert.Contains(message, await FailsAsync(Hass(registry: EmptyRegistry), args));

    [Fact]
    public async Task Script_update_checks_the_script_first() =>
        Assert.Contains(
            "Script not found: script.nope.",
            await FailsAsync(
                Hass(scripts: NoScripts, states: NoStates),
                "script",
                "update",
                "script.nope",
                "--data",
                """{"alias":"Nope","sequence":[]}"""
            )
        );

    [Fact]
    public async Task Script_delete_of_a_yaml_script_says_where_it_is_kept() =>
        Assert.Contains(
            "script.yaml_only is not stored in scripts.yaml",
            await FailsAsync(
                Hass(scripts: NoScripts, states: YamlScriptState),
                "script",
                "delete",
                "script.yaml_only"
            )
        );
}
