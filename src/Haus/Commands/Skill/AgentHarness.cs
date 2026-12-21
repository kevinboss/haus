namespace Haus.Commands.Skill;

/// <summary>
/// An AI coding agent haus can install its skill for, including its skill folder under the
/// home directory and the environment variables its shells set.
/// </summary>
internal sealed record AgentHarness(
    string Name,
    string SkillFolder,
    string SessionVariable,
    params string[] Markers
)
{
    public static readonly AgentHarness Claude = new(
        "claude",
        Path.Combine(".claude", "skills", "haus"),
        "CLAUDE_CODE_SESSION_ID",
        "CLAUDECODE"
    );

    public static readonly AgentHarness Agy = new(
        "agy",
        Path.Combine(".gemini", "config", "skills", "haus"),
        "AGY_SESSION_ID",
        "ANTIGRAVITY_CLI_ALIAS",
        "AGY_SESSION_ID"
    );

    public static readonly AgentHarness Pi = new(
        "pi",
        Path.Combine(".pi", "agent", "skills", "haus"),
        "PI_SESSION_ID",
        "PI_CODING_AGENT",
        "PI_SESSION_ID"
    );

    // A session started inside another agent inherits that agent's variables too, so a
    // shell can carry the markers of several. The first match in this order wins.
    private static readonly AgentHarness[] DetectionOrder = [Pi, Claude, Agy];

    public static IReadOnlyList<string> Names => [Claude.Name, Agy.Name, Pi.Name];

    public static AgentHarness? Detect(Func<string, string?> environment) =>
        DetectionOrder.FirstOrDefault(h =>
            h.Markers.Any(m => !string.IsNullOrEmpty(environment(m)))
        );

    public static AgentHarness FromName(string name) => DetectionOrder.Single(h => h.Name == name);

    public string SkillFile(string home) => Path.Combine(home, SkillFolder, "SKILL.md");
}
