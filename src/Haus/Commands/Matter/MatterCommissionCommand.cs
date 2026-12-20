using System.CommandLine;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Matter;

public sealed class MatterCommissionCommand(IAuthService auth, IHassClient client)
    : HausCommand<MatterCommissionCommand.Settings>(auth)
{
    private const string QrPrefix = "MT:";
    private static readonly int[] ManualCodeLengths = [11, 21];

    private static readonly Argument<string> CodeArgument = new("code")
    {
        Description =
            "Setup code: the MT:... QR payload or the numeric pairing code (dashes allowed)",
    };

    private static readonly Option<bool> NetworkOnlyOption = new("--network-only")
    {
        Description =
            "Only look for the device on the IP network (already shared from another controller). Default also onboards over Bluetooth.",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<MatterCommissionCommand, Settings>(
            services,
            "commission",
            "Commission a new Matter device with its setup code",
            result => new Settings
            {
                Code = result.GetRequiredValue(CodeArgument),
                NetworkOnly = result.GetValue(NetworkOnlyOption),
            },
            CodeArgument,
            NetworkOnlyOption
        );

    public sealed record Settings : HausSettings
    {
        public required string Code { get; init; }

        public bool NetworkOnly { get; init; }

        public string NormalizedCode =>
            IsQrPayload(Code) ? Code.Trim() : new string(Code.Where(char.IsDigit).ToArray());

        public override string? Validate()
        {
            if (IsQrPayload(Code))
                return null;

            var digits = Code.Where(char.IsDigit).Count();
            var onlyDigitsAndSeparators = Code.All(c => char.IsDigit(c) || c is '-' or ' ');
            return onlyDigitsAndSeparators && ManualCodeLengths.Contains(digits)
                ? null
                : "Code must be an MT:... QR payload or an 11- or 21-digit pairing code.";
        }

        private static bool IsQrPayload(string code) =>
            code.Trim().StartsWith(QrPrefix, StringComparison.Ordinal);
    }

    protected override async Task<int> RunAsync(
        Settings settings,
        CancellationToken cancellationToken
    )
    {
        var code = settings.NormalizedCode;
        await client.Matter.CommissionAsync(code, settings.NetworkOnly, cancellationToken);

        OutputHelper.WriteResult(
            settings,
            new { action = "commissioned", network_only = settings.NetworkOnly },
            () =>
                AnsiConsole.MarkupLine(
                    "[green]Commissioned[/] the Matter device. Find it with [bold]haus device list[/] and rename it."
                ),
            () => Console.WriteLine("commissioned")
        );

        return 0;
    }
}
