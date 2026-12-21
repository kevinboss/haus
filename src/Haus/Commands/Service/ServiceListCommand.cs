using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Service;

public sealed class ServiceListCommand(IAuthService auth, IHassClient client)
    : HausCommand<ServiceListCommand.Settings>(auth)
{
    public static Command Define(IServiceProvider services) =>
        Cli.Define<ServiceListCommand, Settings>(
            services,
            "list",
            "List available services by domain",
            _ => new Settings()
        );

    public sealed record Settings : HausSettings;

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var domains = (await client.Services.ListAsync(cancellationToken))
            .OrderBy(d => d.Domain)
            .Select(d => d with { Services = d.Services.OrderBy(s => s.Key).ToDictionary() })
            .ToList();

        OutputHelper.WriteResult(
            settings,
            domains,
            () =>
            {
                var table = new Table()
                    .Border(TableBorder.Rounded)
                    .AddColumn("Domain")
                    .AddColumn("Services");

                foreach (var domain in domains)
                {
                    var serviceNames = string.Join(", ", domain.Services.Keys);
                    table.AddRow(domain.Domain.EscapeMarkup(), serviceNames.EscapeMarkup());
                }

                AnsiConsole.Write(table);
                AnsiConsole.MarkupLine(
                    $"[dim]{OutputHelper.Count(domains.Sum(d => d.Services.Count), "service")} across {OutputHelper.Count(domains.Count, "domain")}[/]"
                );
            },
            () =>
            {
                OutputHelper.WriteColumns(
                    ["DOMAIN", "SERVICES"],
                    domains.Select(d => new[] { d.Domain, string.Join(", ", d.Services.Keys) })
                );
            }
        );

        return 0;
    }
}
