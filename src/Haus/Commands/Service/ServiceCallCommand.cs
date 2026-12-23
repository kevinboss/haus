using System.CommandLine;
using System.Net;
using System.Text.Json;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Service;

public sealed class ServiceCallCommand(IAuthService auth, IHassClient client)
    : HausCommand<ServiceCallCommand.Settings>(auth)
{
    private static readonly Argument<string> ServiceArgument = new("domain.service")
    {
        Description = "Service to call (e.g. light.turn_on, vacuum.start)",
    };

    private static readonly Option<string?> EntityIdOption = new("--entity")
    {
        Description = "Target entity ID (shorthand for --data '{\"entity_id\": \"...\"}')",
        HelpName = "ENTITY_ID",
    };

    private static readonly Option<string?> DataOption = new("--data")
    {
        Description = "Service data as JSON",
        HelpName = "JSON",
    };

    private static readonly Option<string?> FromFileOption = new("--from-file")
    {
        Description = "Read service data JSON from a file (use --from-file=- for stdin)",
        HelpName = "PATH",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<ServiceCallCommand, Settings>(
            services,
            "call",
            "Call a service (e.g. light.turn_on, vacuum.start)",
            result => new Settings
            {
                Service = result.GetRequiredValue(ServiceArgument),
                EntityId = result.GetValue(EntityIdOption),
                Data = result.GetValue(DataOption),
                FromFile = result.GetValue(FromFileOption),
            },
            ServiceArgument,
            EntityIdOption,
            DataOption,
            FromFileOption
        );

    public sealed record Settings : HausSettings
    {
        public required string Service { get; init; }

        public string? EntityId { get; init; }

        public string? Data { get; init; }

        public string? FromFile { get; init; }

        public string Domain => Service[..Service.IndexOf('.')];
        public string ServiceName => Service[(Service.IndexOf('.') + 1)..];

        public override string? Validate()
        {
            var dot = Service.IndexOf('.');
            if (dot <= 0 || dot >= Service.Length - 1)
                return "Service must be in domain.service format (e.g. light.turn_on).";

            if (EntityId is not null && EntityKind.ValidateEntityId(EntityId) is { } entityError)
                return entityError;

            return JsonInput.ValidateOptional(Data, FromFile);
        }
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var domain = settings.Domain;
        var service = settings.ServiceName;

        var data = JsonInput.ReadAs<Dictionary<string, object>>(settings.Data, settings.FromFile);
        if (settings.EntityId is not null)
        {
            data ??= [];
            data["entity_id"] = settings.EntityId;
        }

        JsonElement result;
        try
        {
            result = await client.Services.CallAsync(domain, service, data, cancellationToken);
        }
        catch (HassApiException ex)
            when (ex.StatusCode == HttpStatusCode.BadRequest
                && ex.Message is "400: Bad Request" or "HTTP 400 Bad Request"
            )
        {
            OutputHelper.WriteError(
                settings,
                $"Service call failed for '{domain}.{service}' (400 Bad Request). Run `haus service list` to check the service name and its fields."
            );
            return 1;
        }

        OutputHelper.WriteResult(
            settings,
            new
            {
                action = "called",
                domain,
                service,
                result,
            },
            () => AnsiConsole.MarkupLine($"[green]Called[/] [bold]{domain}.{service}[/]"),
            () => Console.WriteLine($"{domain}.{service}")
        );

        return 0;
    }
}
