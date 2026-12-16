using System.Text.Json.Serialization;

namespace AnalysisWorker;

public sealed record WordScoreDto(string Text, int Count);

public sealed record ClusterInfo(
    int Index,
    int Hue,
    string Representative,
    string[] Members,
    int Count,
    Dictionary<string, int> DistanceByMember)
{
    [JsonIgnore]
    public int Forms => Members.Length;
}

public sealed record ErrorRow(
    string Text,
    string? SuggestedText,
    int Distance,
    bool IsCertain,
    int Occurrences,
    int[] Lines,
    int? ClusterIndex,
    int? Hue);

public sealed record AnalysisSnapshot(
    int TotalWords,
    int UniqueGroups,
    WordScoreDto[] RawFrequencies,
    WordScoreDto[] GroupedWords,
    int MaxRawScore,
    int MaxGroupedScore,
    ClusterInfo[] Clusters,
    ErrorRow[] ErrorRows,
    double EngineMs);

public sealed record AnalysisResponse(
    bool Success,
    AnalysisSnapshot? Snapshot,
    string? Error);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(AnalysisResponse))]
public sealed partial class AnalysisJsonContext : JsonSerializerContext;
