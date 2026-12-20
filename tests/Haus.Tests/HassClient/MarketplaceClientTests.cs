using System.Text.Json;
using Haus.HassClient;

namespace Haus.Tests.HassClient;

public sealed class MarketplaceClientTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static ConfigEntry Entry(string domain) =>
        new(
            EntryId: "e1",
            Domain: domain,
            Title: domain,
            Source: "user",
            State: "loaded",
            SupportsOptions: false,
            SupportsRemoveDevice: false,
            SupportsUnload: true,
            SupportsReconfigure: null,
            DisabledBy: null,
            Reason: null,
            PrefDisableNewEntities: false,
            PrefDisablePolling: false
        );

    private static (MarketplaceClient Client, List<string> Sent) Client(params string[] domains)
    {
        var sent = new List<string>();
        var ws = InterfaceFake<IHassWebSocketClient>.Create(
            new()
            {
                [nameof(IHassWebSocketClient.ListConfigEntriesAsync)] = _ =>
                    Task.FromResult<IReadOnlyList<ConfigEntry>>(domains.Select(Entry).ToList()),
                [nameof(IHassWebSocketClient.SendMarketplaceCommandAsync)] = args =>
                {
                    var fields = (IReadOnlyDictionary<string, object?>?)args[2];
                    sent.Add($"{args[0]}/{args[1]} {JsonSerializer.Serialize(fields)}");
                    return Task.FromResult(JsonSerializer.Deserialize<JsonElement>("{}"));
                },
            }
        );
        return (new MarketplaceClient(ws), sent);
    }

    [Fact]
    public async Task Standalone_HACS_uses_download_and_remove()
    {
        var (client, sent) = Client("sun", "hacs");

        await client.InstallAsync("605635573", "v6.1.0", Ct);
        await client.UninstallAsync("605635573", Ct);

        Assert.Equal(
            [
                """hacs/repository/download {"repository":"605635573","version":"v6.1.0"}""",
                """hacs/repository/remove {"repository":"605635573"}""",
            ],
            sent
        );
    }

    [Fact]
    public async Task Marketplace_uses_install_and_uninstall_under_its_own_domain()
    {
        var (client, sent) = Client("marketplace");

        await client.InstallAsync("605635573", cancellationToken: Ct);
        await client.UninstallAsync("605635573", Ct);
        await client.AddCustomAsync("https://github.com/frenck/spook", "integration", Ct);

        Assert.Equal(
            [
                """marketplace/repository/install {"repository":"605635573"}""",
                """marketplace/repository/uninstall {"repository":"605635573"}""",
                """marketplace/repositories/add {"repository":"https://github.com/frenck/spook","category":"integration"}""",
            ],
            sent
        );
    }

    [Fact]
    public async Task Without_Marketplace_or_HACS_the_error_says_so()
    {
        var (client, _) = Client("sun", "met");

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.ListAsync(cancellationToken: Ct)
        );

        Assert.Contains("Neither the Marketplace nor HACS is set up", ex.Message);
    }
}
