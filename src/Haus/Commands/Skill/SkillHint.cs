using System.Globalization;

namespace Haus.Commands.Skill;

/// <summary>
/// Writes a stderr tip when an AI coding agent's haus skill is missing or out of date, once per
/// session or once a day without a session ID.
/// </summary>
internal static class SkillHint
{
    private const string StateFile = "skill-hint";

    /// <summary>
    /// The hint, or null when the installed skill matches the shipped one or this session was
    /// already told.
    /// </summary>
    public static string? For(
        string? installed,
        string shipped,
        string sessionKey,
        string? lastHinted
    )
    {
        if (installed == shipped || sessionKey == lastHinted)
            return null;
        return installed is null
            ? "Tip: `haus skill install` adds the haus skill, which lists every command and its output."
            : "Tip: `haus skill install --force` updates the haus skill to this version of haus.";
    }

    /// <summary>The session ID the agent gives, or today's date when it gives none.</summary>
    public static string SessionKey(
        AgentHarness harness,
        Func<string, string?> environment,
        DateOnly today
    ) =>
        environment(harness.SessionVariable) is { Length: > 0 } session
            ? session
            : today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>
    /// Writes the hint to stderr when haus runs inside an agent that should get it. A file
    /// that can't be read or written only means no hint.
    /// </summary>
    public static void Write(Func<string, string?> environment, string home, string? stateFolder)
    {
        if (AgentHarness.Detect(environment) is not { } harness || stateFolder is null)
            return;
        try
        {
            var skillFile = harness.SkillFile(home);
            var installed = File.Exists(skillFile) ? File.ReadAllText(skillFile) : null;
            var statePath = Path.Combine(stateFolder, StateFile);
            var lastHinted = File.Exists(statePath) ? File.ReadAllText(statePath).Trim() : null;
            var sessionKey = SessionKey(harness, environment, DateOnly.FromDateTime(DateTime.Now));
            if (For(installed, ShippedSkill.Text, sessionKey, lastHinted) is not { } hint)
                return;
            Directory.CreateDirectory(stateFolder);
            File.WriteAllText(statePath, sessionKey);
            Console.Error.WriteLine(hint);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
