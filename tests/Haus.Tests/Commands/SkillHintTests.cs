using Haus.Commands.Skill;

namespace Haus.Tests.Commands;

public sealed class SkillHintTests : IDisposable
{
    private const string Shipped = "---\nname: haus\n---\nCurrent skill.\n";
    private static readonly DateOnly Today = new(2026, 12, 22);

    private readonly string _home = Directory.CreateTempSubdirectory("haus-skill-").FullName;

    public void Dispose() => Directory.Delete(_home, recursive: true);

    private static Func<string, string?> Env(params (string Name, string Value)[] variables) =>
        name => variables.FirstOrDefault(v => v.Name == name).Value;

    [Theory]
    [InlineData("CLAUDECODE", "claude")]
    [InlineData("ANTIGRAVITY_CLI_ALIAS", "agy")]
    [InlineData("AGY_SESSION_ID", "agy")]
    [InlineData("PI_CODING_AGENT", "pi")]
    [InlineData("PI_SESSION_ID", "pi")]
    public void Each_agent_is_known_by_its_markers(string marker, string agent) =>
        Assert.Equal(agent, AgentHarness.Detect(Env((marker, "1")))?.Name);

    [Fact]
    public void Pi_started_from_claude_code_counts_as_pi() =>
        Assert.Equal(
            AgentHarness.Pi,
            AgentHarness.Detect(Env(("CLAUDECODE", "1"), ("PI_CODING_AGENT", "1")))
        );

    [Fact]
    public void A_plain_shell_is_no_agent() => Assert.Null(AgentHarness.Detect(Env()));

    [Theory]
    [InlineData("claude", ".claude/skills/haus/SKILL.md")]
    [InlineData("agy", ".gemini/config/skills/haus/SKILL.md")]
    [InlineData("pi", ".pi/agent/skills/haus/SKILL.md")]
    public void Each_agent_loads_the_skill_from_its_own_folder(string agent, string file) =>
        Assert.Equal(
            Path.Combine("/home/x", file),
            AgentHarness.FromName(agent).SkillFile("/home/x")
        );

    [Fact]
    public void A_missing_skill_gets_the_install_hint() =>
        Assert.Equal(
            "Tip: `haus skill install` adds the haus skill, which lists every command and its output.",
            SkillHint.For(null, Shipped, "s1", lastHinted: null)
        );

    [Fact]
    public void An_older_skill_gets_the_update_hint() =>
        Assert.Equal(
            "Tip: `haus skill install --force` updates the haus skill to this version of haus.",
            SkillHint.For("old", Shipped, "s1", lastHinted: null)
        );

    [Fact]
    public void A_current_skill_gets_no_hint() =>
        Assert.Null(SkillHint.For(Shipped, Shipped, "s1", lastHinted: null));

    [Fact]
    public void A_session_that_was_told_is_not_told_again() =>
        Assert.Null(SkillHint.For(null, Shipped, "s1", lastHinted: "s1"));

    [Fact]
    public void The_session_id_keys_the_hint_and_the_date_stands_in_without_one()
    {
        Assert.Equal(
            "p1",
            SkillHint.SessionKey(AgentHarness.Pi, Env(("PI_SESSION_ID", "p1")), Today)
        );
        Assert.Equal("2026-12-22", SkillHint.SessionKey(AgentHarness.Agy, Env(), Today));
    }

    [Fact]
    public void Install_writes_the_shipped_skill_into_the_agents_folder_and_keeps_an_existing_one()
    {
        var installed = SkillInstallCommand.Install(_home, AgentHarness.Agy, force: false);

        Assert.Equal(AgentHarness.Agy.SkillFile(_home), installed);
        Assert.Equal(ShippedSkill.Text, File.ReadAllText(installed!));

        File.WriteAllText(installed!, "edited");
        Assert.Null(SkillInstallCommand.Install(_home, AgentHarness.Agy, force: false));
        Assert.Equal("edited", File.ReadAllText(installed!));

        SkillInstallCommand.Install(_home, AgentHarness.Agy, force: true);
        Assert.Equal(ShippedSkill.Text, File.ReadAllText(installed!));
    }
}
