using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text.Json;

namespace AnalysisWorker;

[SupportedOSPlatform("browser")]
public static partial class WorkerMethods
{
    [JSExport]
    public static string Analyze(string text, int maxEditDistance, double sensitivity)
    {
        AnalysisResponse response;
        try
        {
            var snapshot = AnalysisEngine.Analyze(text, maxEditDistance, sensitivity);
            response = new AnalysisResponse(true, snapshot, null);
        }
        catch (ArgumentException ex)
        {
            response = new AnalysisResponse(false, null, $"FuzzyScorer rejected the input: {ex.Message}");
        }

        return JsonSerializer.Serialize(response, AnalysisJsonContext.Default.AnalysisResponse);
    }
}
