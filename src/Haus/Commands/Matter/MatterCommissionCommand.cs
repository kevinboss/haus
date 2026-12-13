using System.ComponentModel;
using Haus.Auth;
using Haus.HassClient;
using Haus.Output;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Haus.Commands.Matter;

public sealed class MatterCommissionCommand(IAuthService auth, IHassClient client)
    : HausCommand<MatterCommissionCommand.Settings>(auth)
{
    private const string QrPrefix = "MT:";
    private static readonly int[] ManualCodeLengths = [11, 21];

    public sealed class Settings : HausSettings
    {
        [CommandArgument(0, "<code>")]
        [Description(
            "Setup code: the MT:... QR payload or the numeric pairing code (dashes allowed)"
        )]
        public required string Code { get; init; }

        [CommandOption("--network-only")]
        [Description(
            "Only look for the device on the IP network (already shared from another controller). Default also onboards over Bluetooth."
        )]
        public bool NetworkOnly { get; init; }

        public string NormalizedCode =>
            IsQrPayload(Code) ? Code.Trim() : new string(Code.Where(char.IsDigit).ToArray());

        public override ValidationResult Validate()
        {
            if (IsQrPayload(Code))
                return ValidationResult.Success();

            var digits = Code.Where(char.IsDigit).Count();
            var onlyDigitsAndSeparators = Code.All(c => char.IsDigit(c) || c is '-' or ' ');
            return onlyDigitsAndSeparators && ManualCodeLengths.Contains(digits)
                ? ValidationResult.Success()
                : ValidationResult.Error(
                    "Code must be an MT:... QR payload or an 11- or 21-digit pairing code."
                );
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
