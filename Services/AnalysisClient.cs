using System.Diagnostics;
using System.Text.Json;
using AnalysisWorker;
using Microsoft.JSInterop;

namespace FuzzyScorer.Demo.Services;

public sealed record AnalysisRun(AnalysisSnapshot? Snapshot, string? Error, double ElapsedMs);

public sealed class AnalysisClient(IJSRuntime jsRuntime) : IAsyncDisposable
{
    private const string AnalyzeMethod = "AnalysisWorker.WorkerMethods.Analyze";
    private const int AnalysisTimeoutMs = 60_000;

    private WebWorkerClient? worker;
    private Task<WebWorkerClient>? initialization;

    public async Task<AnalysisRun> AnalyzeAsync(
        string text,
        int maxEditDistance,
        double sensitivity,
        CancellationToken cancellationToken)
    {
        var client = await GetWorkerAsync();

        var stopwatch = Stopwatch.StartNew();
        var json = await client.InvokeAsync<string>(
            AnalyzeMethod,
            [text, maxEditDistance, sensitivity],
            AnalysisTimeoutMs,
            cancellationToken);
        var response = JsonSerializer.Deserialize(json, AnalysisJsonContext.Default.AnalysisResponse)
            ?? throw new InvalidOperationException("The analysis worker returned an empty response.");
        stopwatch.Stop();

        return new AnalysisRun(response.Snapshot, response.Error, stopwatch.Elapsed.TotalMilliseconds);
    }

    private async Task<WebWorkerClient> GetWorkerAsync()
    {
        if (worker is not null)
        {
            return worker;
        }

        if (initialization is null)
        {
            initialization = CreateWorkerAsync();
        }

        try
        {
            return await initialization;
        }
        catch
        {
            initialization = null;
            throw;
        }
    }

    private async Task<WebWorkerClient> CreateWorkerAsync()
    {
        var client = await WebWorkerClient.CreateAsync(jsRuntime);

        try
        {
            // Warm up the worker runtime, FuzzyScorer JIT, and JSON paths with a tiny typo-laden sample.
            await client.InvokeAsync<string>(
                AnalyzeMethod,
                ["warmup warmp warmup alpha alhpa beta beta betta", 1, 0.02],
                AnalysisTimeoutMs);
        }
        catch
        {
            await client.DisposeAsync();
            throw;
        }

        worker = client;
        return client;
    }

    public async ValueTask DisposeAsync()
    {
        if (initialization is not null)
        {
            try
            {
                await initialization;
            }
            catch
            {
                // Initialization failed; nothing to dispose.
            }
        }

        if (worker is not null)
        {
            await worker.DisposeAsync();
            worker = null;
        }
    }
}
