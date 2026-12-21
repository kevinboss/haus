namespace Haus.Commands.Skill;

/// <summary>The SKILL.md built into this version of haus.</summary>
internal static class ShippedSkill
{
    private const string ResourceName = "Haus.Resources.SKILL.md";

    public static string Text { get; } = Read();

    private static string Read()
    {
        using var stream = typeof(ShippedSkill).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException(
                $"Embedded resource '{ResourceName}' not found."
            );
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
