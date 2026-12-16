using System.Diagnostics;
using global::FuzzyScorer;

namespace AnalysisWorker;

internal static class AnalysisEngine
{
    private static readonly int[] GroupHues = [217, 27, 160, 0, 262, 190, 330, 85, 20, 245];

    public static AnalysisSnapshot Analyze(string inputText, int maxEditDistance, double sensitivity)
    {
        var stopwatch = Stopwatch.StartNew();

        var rawFrequencies = WordScorer.GetWordFrequencies(inputText, CancellationToken.None);
        var groupedWords = WordScorer.GroupSimilarWords(inputText, maxEditDistance, CancellationToken.None);
        var result = new global::FuzzyScorer.FuzzyScorer()
            .Score(inputText, sensitivity, CancellationToken.None);

        var maxRawScore = rawFrequencies.Count > 0
            ? rawFrequencies.Max(word => word.Count)
            : 1;
        var maxGroupedScore = groupedWords.Count > 0
            ? groupedWords.Max(word => word.Count)
            : 1;

        var clusters = BuildClusters(result, maxEditDistance, out var clusterByMember);

        var errorRows = new ErrorRow[result.Errors.Count];
        for (var index = 0; index < result.Errors.Count; index++)
        {
            var error = result.Errors[index];
            clusterByMember.TryGetValue(error.Text, out var cluster);
            var suggested = error.SuggestedText;
            var distance = suggested is null
                ? -1
                : EditDistance(error.Text, suggested, maxEditDistance);

            errorRows[index] = new ErrorRow(
                error.Text,
                suggested,
                distance,
                error.IsCertain,
                error.Occurrences,
                error.LineNumbers.ToArray(),
                cluster?.Index,
                cluster?.Hue);
        }

        stopwatch.Stop();

        return new AnalysisSnapshot(
            result.TotalWords,
            result.UniqueGroups,
            rawFrequencies.Select(word => new WordScoreDto(word.Text, word.Count)).ToArray(),
            groupedWords.Select(word => new WordScoreDto(word.Text, word.Count)).ToArray(),
            maxRawScore,
            maxGroupedScore,
            clusters,
            errorRows,
            stopwatch.Elapsed.TotalMilliseconds);
    }

    private static ClusterInfo[] BuildClusters(
        global::FuzzyScorer.FuzzyScorerResult result,
        int maxEditDistance,
        out Dictionary<string, ClusterInfo> clusterByMember)
    {
        // Assign hues by cluster size so the largest clusters get the most distinct colors.
        var huesByRepresentative = result.WordGroups
            .OrderByDescending(group => group.Count)
            .ThenBy(group => group.Representative, StringComparer.OrdinalIgnoreCase)
            .Select((group, rank) => (group.Representative, Hue: GroupHues[rank % GroupHues.Length]))
            .ToDictionary(entry => entry.Representative, entry => entry.Hue, StringComparer.OrdinalIgnoreCase);

        var clusters = new List<ClusterInfo>(result.WordGroups.Count);
        clusterByMember = new Dictionary<string, ClusterInfo>(StringComparer.OrdinalIgnoreCase);

        var index = 0;
        foreach (var group in result.WordGroups)
        {
            var hue = huesByRepresentative[group.Representative];
            var distances = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            foreach (var member in group.Members)
            {
                distances[member] = EditDistance(member, group.Representative, maxEditDistance);
            }

            var info = new ClusterInfo(
                index++,
                hue,
                group.Representative,
                group.Members.ToArray(),
                group.Count,
                distances);

            clusters.Add(info);
            clusterByMember[group.Representative] = info;

            foreach (var member in group.Members)
            {
                clusterByMember[member] = info;
            }
        }

        return clusters.ToArray();
    }

    /// <summary>
    /// Finds the Levenshtein distance using the library's public
    /// <see cref="global::FuzzyScorer.WordScorer.AreWordsSimilar"/> predicate, so the demo
    /// never reimplements the comparison. Returns -1 when nothing matches within the limit.
    /// </summary>
    private static int EditDistance(string word, string candidate, int maxDistance)
    {
        for (var distance = 0; distance <= maxDistance; distance++)
        {
            if (WordScorer.AreWordsSimilar(word, candidate, distance))
            {
                return distance;
            }
        }

        return -1;
    }
}
