using System.CommandLine;
using Haus.Output;
using Spectre.Console;

namespace Haus.Commands.Skill;

public sealed class SkillInstallCommand : CliCommand<SkillInstallCommand.Settings>
{
    private static readonly Option<bool> ForceOption = new("--force", "-f")
    {
        Description = "Overwrite an existing SKILL.md without prompting",
    };

    private static readonly Option<string?> AgentOption = Cli.OneOf(
        new Option<string?>("--agent")
        {
            Description =
                "The agent to install the skill for. Defaults to the agent haus runs in, or Claude Code.",
        },
        [.. AgentHarness.Names]
    );

    public static Command Define(IServiceProvider services) =>
        Cli.Define<SkillInstallCommand, Settings>(
            services,
            "install",
            "Install the Haus skill for Claude Code, agy or pi",
            result => new Settings
            {
                Force = result.GetValue(ForceOption),
                Agent = result.GetValue(AgentOption),
            },
            ForceOption,
            AgentOption
        );

    public sealed record Settings : HausSettings
    {
        public bool Force { get; init; }

        public string? Agent { get; init; }
    }

    public override Task<int> ExecuteAsync(Settings settings, CancellationToken cancellationToken)
    {
        if (Home() is not { } home)
        {
            OutputHelper.WriteError(settings, "Could not resolve home directory.");
            return Task.FromResult(1);
        }

        var harness = settings.Agent is { } name
            ? AgentHarness.FromName(name)
            : AgentHarness.Detect(Environment.GetEnvironmentVariable) ?? AgentHarness.Claude;
        if (Install(home, harness, settings.Force) is not { } targetFile)
        {
            OutputHelper.WriteError(
                settings,
                $"{harness.SkillFile(home)} already exists. Use --force to overwrite."
            );
            return Task.FromResult(1);
        }

        OutputHelper.WriteResult(
            settings,
            new
            {
                action = "installed",
                agent = harness.Name,
                path = targetFile,
            },
            humanOutput: () =>
                AnsiConsole.MarkupLine(
                    $"[green]Installed[/] skill to [bold]{targetFile.EscapeMarkup()}[/]"
                ),
            porcelainOutput: () => Console.WriteLine(targetFile)
        );
        return Task.FromResult(0);
    }

    /// <summary>
    /// Writes the shipped skill into the skill folder of <paramref name="harness"/> below
    /// <paramref name="home"/> and returns its path, or null when the file exists and
    /// <paramref name="force"/> is not set.
    /// </summary>
    internal static string? Install(string home, AgentHarness harness, bool force)
    {
        var targetFile = harness.SkillFile(home);
        if (File.Exists(targetFile) && !force)
            return null;
        Directory.CreateDirectory(Path.GetDirectoryName(targetFile)!);
        File.WriteAllText(targetFile, ShippedSkill.Text);
        return targetFile;
    }

    internal static string? Home() =>
        Environment.GetEnvironmentVariable("HOME") is { Length: > 0 } home ? home
        : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
            is { Length: > 0 } profile
            ? profile
        : null;
}
