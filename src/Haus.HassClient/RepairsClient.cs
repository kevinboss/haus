using System.Text.Json;

namespace Haus.HassClient;

public interface IRepairsClient
{
    Task<IReadOnlyList<RepairIssue>> ListAsync(CancellationToken cancellationToken = default);
    Task<RepairIssue?> GetAsync(
        string domain,
        string issueId,
        CancellationToken cancellationToken = default
    );
    Task<JsonElement> GetIssueDataAsync(
        string domain,
        string issueId,
        CancellationToken cancellationToken = default
    );
    Task SetIgnoredAsync(
        string domain,
        string issueId,
        bool ignored,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Starts the issue's fix flow. The step comes back with its description and menu labels
    /// translated, as the UI shows them.
    /// </summary>
    Task<OptionsFlowStep> StartFixAsync(
        RepairIssue issue,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Submits input to the issue's fix flow. The next step or result comes back translated,
    /// like <see cref="StartFixAsync"/>.
    /// </summary>
    Task<OptionsFlowStep> SubmitFixAsync(
        RepairIssue issue,
        string flowId,
        object userInput,
        CancellationToken cancellationToken = default
    );

    /// <summary>Reads the issue's fix flow again, translated like <see cref="StartFixAsync"/>.</summary>
    Task<OptionsFlowStep> GetFixAsync(
        RepairIssue issue,
        string flowId,
        CancellationToken cancellationToken = default
    );

    Task AbortFixAsync(string flowId, CancellationToken cancellationToken = default);
}

internal sealed class RepairsClient(IHassWebSocketClient ws, IHassApiClient rest) : IRepairsClient
{
    private const string TranslationCategory = "issues";
    private const string TranslationLanguage = "en";

    public async Task<IReadOnlyList<RepairIssue>> ListAsync(
        CancellationToken cancellationToken = default
    )
    {
        var issues = await ws.ListRepairIssuesAsync(cancellationToken);
        if (issues.Count == 0)
            return issues;

        var domains = issues.Select(i => i.Domain).Distinct(StringComparer.Ordinal).ToArray();
        var resources = await GetResourcesAsync(domains, cancellationToken);
        return issues.Select(i => Localize(i, resources)).ToList();
    }

    public async Task<RepairIssue?> GetAsync(
        string domain,
        string issueId,
        CancellationToken cancellationToken = default
    )
    {
        var issues = await ListAsync(cancellationToken);
        return issues.FirstOrDefault(i => i.Domain == domain && i.IssueId == issueId);
    }

    public Task<JsonElement> GetIssueDataAsync(
        string domain,
        string issueId,
        CancellationToken cancellationToken = default
    ) => ws.GetRepairIssueDataAsync(domain, issueId, cancellationToken);

    public Task SetIgnoredAsync(
        string domain,
        string issueId,
        bool ignored,
        CancellationToken cancellationToken = default
    ) => ws.SetRepairIssueIgnoredAsync(domain, issueId, ignored, cancellationToken);

    public async Task<OptionsFlowStep> StartFixAsync(
        RepairIssue issue,
        CancellationToken cancellationToken = default
    )
    {
        var step = await rest.StartRepairFlowAsync(issue.Domain, issue.IssueId, cancellationToken);
        return await LocalizeStepAsync(issue, step, cancellationToken);
    }

    public async Task<OptionsFlowStep> SubmitFixAsync(
        RepairIssue issue,
        string flowId,
        object userInput,
        CancellationToken cancellationToken = default
    )
    {
        var step = await rest.ConfigureRepairFlowAsync(flowId, userInput, cancellationToken);
        return await LocalizeStepAsync(issue, step, cancellationToken);
    }

    public async Task<OptionsFlowStep> GetFixAsync(
        RepairIssue issue,
        string flowId,
        CancellationToken cancellationToken = default
    )
    {
        var step = await rest.GetRepairFlowAsync(flowId, cancellationToken);
        return await LocalizeStepAsync(issue, step, cancellationToken);
    }

    public Task AbortFixAsync(string flowId, CancellationToken cancellationToken = default) =>
        rest.AbortRepairFlowAsync(flowId, cancellationToken);

    private async Task<IReadOnlyDictionary<string, string>> GetResourcesAsync(
        string[] domains,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return await ws.GetTranslationsAsync(
                TranslationLanguage,
                TranslationCategory,
                domains,
                cancellationToken
            );
        }
        catch (InvalidOperationException)
        {
            return new Dictionary<string, string>();
        }
    }

    private static RepairIssue Localize(
        RepairIssue issue,
        IReadOnlyDictionary<string, string> resources
    )
    {
        var prefix = IssuePrefix(issue);
        var placeholders = Placeholders(issue.TranslationPlaceholders);
        var title = Lookup(resources, $"{prefix}.title", placeholders)
            ?? $"{issue.Domain}: {issue.LocalizationKey}";
        var description = Lookup(resources, $"{prefix}.description", placeholders);

        return issue with
        {
            Title = title,
            Description = description,
        };
    }

    private async Task<OptionsFlowStep> LocalizeStepAsync(
        RepairIssue issue,
        OptionsFlowStep step,
        CancellationToken cancellationToken
    )
    {
        var resources = await GetResourcesAsync([issue.Domain], cancellationToken);
        var prefix = $"{IssuePrefix(issue)}.fix_flow";
        var placeholders = Placeholders(
            issue.TranslationPlaceholders,
            step.DescriptionPlaceholders
        );
        var descriptionKey = step.Type switch
        {
            "abort" => $"{prefix}.abort.{step.Reason}",
            "create_entry" => $"{prefix}.create_entry.{step.Description}",
            _ => $"{prefix}.step.{step.StepId}.description",
        };

        return step with
        {
            Description = Lookup(resources, descriptionKey, placeholders) ?? step.Description,
            MenuOptions = LocalizeMenu(
                step.MenuOptions,
                resources,
                $"{prefix}.step.{step.StepId}.menu_options",
                placeholders
            ),
        };
    }

    // HA sends menu options as a list of IDs and leaves the labels to the translations.
    // An object of ID to label is what the UI renders, and what callers can show next to each ID.
    private static JsonElement? LocalizeMenu(
        JsonElement? options,
        IReadOnlyDictionary<string, string> resources,
        string prefix,
        IReadOnlyDictionary<string, string> placeholders
    )
    {
        if (options is not { ValueKind: JsonValueKind.Array } ids)
            return options;

        var labelled = ids.EnumerateArray()
            .Select(o => o.GetString() ?? "")
            .ToDictionary(id => id, id => Lookup(resources, $"{prefix}.{id}", placeholders) ?? "");
        return labelled.Values.Any(label => label.Length > 0)
            ? JsonSerializer.SerializeToElement(labelled)
            : options;
    }

    private static string IssuePrefix(RepairIssue issue) =>
        $"component.{issue.Domain}.{TranslationCategory}.{issue.LocalizationKey}";

    private static Dictionary<string, string> Placeholders(params JsonElement?[] sources)
    {
        var merged = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var source in sources)
        {
            if (source is not { ValueKind: JsonValueKind.Object } obj)
                continue;
            foreach (var placeholder in obj.EnumerateObject())
                merged[placeholder.Name] =
                    placeholder.Value.ValueKind == JsonValueKind.String
                        ? placeholder.Value.GetString() ?? ""
                        : placeholder.Value.ToString();
        }
        return merged;
    }

    private static string? Lookup(
        IReadOnlyDictionary<string, string> resources,
        string key,
        IReadOnlyDictionary<string, string> placeholders
    ) => resources.TryGetValue(key, out var text) ? ApplyPlaceholders(text, placeholders) : null;

    private static string ApplyPlaceholders(
        string text,
        IReadOnlyDictionary<string, string> placeholders
    )
    {
        foreach (var (name, value) in placeholders)
            text = text.Replace($"{{{name}}}", value, StringComparison.Ordinal);
        return text;
    }
}
