using System.CommandLine;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Skill;

public sealed class SkillInstallCommand : CliCommand<SkillInstallCommand.Settings>
{
    private const string ResourceName = "Haus.Resources.SKILL.md";

    private static readonly Option<bool> ForceOption = new("--force", "-f")
    {
        Description = "Overwrite an existing SKILL.md without prompting",
    };

    public static Command Define(IServiceProvider services) =>
        Cli.Define<SkillInstallCommand, Settings>(
            services,
            "install",
            "Install the Haus skill into Claude Code (~/.claude/skills/haus/)",
            result => new Settings { Force = result.GetValue(ForceOption) },
            ForceOption
        );

    public sealed record Settings : HausSettings
    {
        public bool Force { get; init; }
    }

    public override Task<int> ExecuteAsync(Settings settings, CancellationToken cancellationToken)
    {
        var home = Environment.GetEnvironmentVariable("HOME")
            ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrEmpty(home))
        {
            OutputHelper.WriteError(settings, "Could not resolve home directory.");
            return Task.FromResult(1);
        }

        var targetDir = Path.Combine(home, ".claude", "skills", "haus");
        var targetFile = Path.Combine(targetDir, "SKILL.md");

        if (File.Exists(targetFile) && !settings.Force)
        {
            OutputHelper.WriteError(
                settings,
                $"{targetFile} already exists. Use --force to overwrite."
            );
            return Task.FromResult(1);
        }

        using var stream = typeof(SkillInstallCommand).Assembly.GetManifestResourceStream(
            ResourceName
        ) ?? throw new InvalidOperationException($"Embedded resource '{ResourceName}' not found.");

        Directory.CreateDirectory(targetDir);
        using (var output = File.Create(targetFile))
            stream.CopyTo(output);

        OutputHelper.WriteResult(
            settings,
            new { action = "installed", path = targetFile },
            humanOutput: () =>
                AnsiConsole.MarkupLine(
                    $"[green]Installed[/] skill to [bold]{targetFile.EscapeMarkup()}[/]"
                ),
            porcelainOutput: () => Console.WriteLine(targetFile)
        );

        return Task.FromResult(0);
    }
}
