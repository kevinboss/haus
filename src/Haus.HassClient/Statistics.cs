using System.Text.Json;
using System.Text.Json.Serialization;
using JetBrains.Annotations;

namespace Haus.HassClient;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record StatisticsRow(
    [property: JsonPropertyName("start")] JsonElement Start,
    [property: JsonPropertyName("mean")] double? Mean,
    [property: JsonPropertyName("min")] double? Min,
    [property: JsonPropertyName("max")] double? Max,
    [property: JsonPropertyName("sum")] double? Sum
);

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record StatisticMetadata(
    [property: JsonPropertyName("statistic_id")] string StatisticId,
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("source")] string? Source,
    [property: JsonPropertyName("statistics_unit_of_measurement")] string? Unit,
    [property: JsonPropertyName("unit_class")] string? UnitClass,
    [property: JsonPropertyName("has_mean")] bool HasMean,
    [property: JsonPropertyName("has_sum")] bool HasSum
);

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record StatisticsIssue(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("data")] JsonElement? Data
);
