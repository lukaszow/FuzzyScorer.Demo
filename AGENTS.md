# AGENTS.md

## Project
Blazor WebAssembly demo app for the `FuzzyScorer` NuGet package (Levenshtein-distance word clustering). Targets **.NET 11.0** (`Microsoft.NET.Sdk.BlazorWebAssembly`, nullable + implicit usings on). Uses the .NET 11 `Microsoft.AspNetCore.Components.Gateway` host (replaces the deprecated `WebAssembly.DevServer`) with `StaticWebAssetSpaFallbackEnabled`. Analysis runs off the UI thread in a .NET Web Worker project (`AnalysisWorker/`).

## Commands
- **Run**: `dotnet run` → `http://localhost:5231` (profile in `Properties/launchSettings.json`)
- **Build (matches CI)**: `dotnet build --configuration Release -warnaserror`
- **After bumping the `FuzzyScorer` package version**: delete `bin/` and `obj/` (root and `AnalysisWorker/`) before building. NuGet-cached DLL timestamps can be older than the generated WebCIL asset, leaving a stale `_framework/FuzzyScorer.*.wasm` that fails at runtime with `MissingMethodException`.
- No solution file, no tests. The root build also builds the referenced `AnalysisWorker` project. CI (`.github/workflows/build.yml`) runs the Release build on `main`.
- Dependabot (`.github/dependabot.yml`) keeps NuGet, GitHub Actions, and the `tools/` npm packages updated.

## Demo GIF
- `demo.gif` (repo root, next to `screenshot.png`) is generated from the running app by `tools/record-demo.mjs`:
  `cd tools && npm ci && node record-demo.mjs`
- Node 18+ and a locally installed Chrome are required; the script starts `dotnet run` when port 5231 is closed and stops it afterwards. Pass `--no-server` to reuse an already running instance.
- The script drives the real UI (Exact/Typical typos/Loose presets, the `Apple` word, `Show all clusters`) and records the header-through-clouds region at 1040 px, so selector or layout changes in `Pages/Home.razor` can break it. `waitForDemo` checks the first four `.kpi-value` tiles (the fifth tile is the analysis-time sparkline).
- Frames come from the Chrome DevTools screencast and are GIF-encoded with a shared palette plus per-frame transparency, so only changed pixels are stored. Defaults: 12 fps, 256 colors, ~1 MB; tune with `--width`, `--fps`, `--colors`, and keep the file under ~1.5 MB.
- Regenerate it when the UI changes noticeably; `--debug-dir <dir>` dumps the captured frames as PNGs for inspection.

## Key details
- Two projects, no solution file: the root Blazor app and `AnalysisWorker/` (Razor class library with `[JSExport]` methods and worker JS). The app csproj excludes `AnalysisWorker/**` from its default globs and references it via `ProjectReference`.
- `Program.cs` registers the scoped `AnalysisClient` (`Services/AnalysisClient.cs`), which owns the `WebWorkerClient` and deserializes worker JSON. The worker initializes once, warms up with a tiny analysis call, then runs every recalculation.
- **Namespace gotcha**: the app's root namespace is `FuzzyScorer.Demo`, which collides with the package namespace `FuzzyScorer`. Always fully qualify package types as `global::FuzzyScorer.*` (see `AnalysisWorker/AnalysisEngine.cs`, `Pages/Home.razor`).
- Package version source of truth is currently **2.3.0** in both `FuzzyScorer.Demo.csproj` and `AnalysisWorker/AnalysisWorker.csproj`; keep them and README in sync.
- Do not modify `FuzzyScorer` library code — it's an external NuGet package.
- The demo starts at edit distance **1**. The sample text keeps the correct spelling most frequent because `ScoreAsync` suggests the most frequent member (longest on ties); higher distances intentionally expose over-merging of unrelated short words.

## API surface used
- Static: `global::FuzzyScorer.WordScorer.GetWordFrequencies(text)`, `.GroupSimilarWords(text, maxEditDistance)`, and `.AreWordsSimilar(a, b, maxDistance)` (looped over 0..max to derive the distance; `ComputeEditDistance` is internal).
- Instance: `new global::FuzzyScorer.FuzzyScorer().Score(text, sensitivity, token)` inside the worker (`AnalysisWorker/AnalysisEngine.cs`). Use the synchronous `Score` there; `ScoreAsync`/Task-based work threw `PlatformNotSupportedException` inside the Web Worker runtime.
- Result data: `FuzzyScorerResult.WordGroups` (`Representative`, `Members`, `Count`) drives the cluster color map; `ErrorEntry.SuggestedText` and `.IsCertain` feed the suggestion column and the `ambiguous` badge.
- JSON contracts live in `AnalysisWorker/AnalysisContracts.cs` with the source-generated `AnalysisJsonContext`; `WordScoreDto`, `ClusterInfo`, `ErrorRow`, and `AnalysisSnapshot` cross the worker boundary. `AnalysisSnapshot.EngineMs` is the in-worker timing; the UI sparkline records host round-trip `ElapsedMs`.

## Structure
- `Pages/Home.razor` (`@page "/"`) is the only page (raw vs. clustered word clouds + error log). Recalculation is async, debounced by 300 ms, and cancelled via `CancellationTokenSource`; the initial analysis runs in `OnAfterRenderAsync` because it needs JS interop for the worker. Keep new handlers awaited so the error log stays in sync. The interactive edit distance is capped at 10 (library limit is 50).
- `AnalysisWorker/` holds `AnalysisEngine` (moved cluster/error logic), `WorkerMethods` (`[JSExport] Analyze`), DTOs, and copies of the .NET 11 worker scripts in `wwwroot/`. `dotnet-web-worker-client.js` resolves the fingerprinted `dotnet.js` from the rewritten preload link (`link[rel="preload"][href*="_framework/dotnet."]`) because this app has no inline import map (strict CSP). CSP in `index.html` allows workers with `worker-src 'self'`.
- Performance visualization: the fifth KPI tile shows the last worker round-trip time plus a 14-sample CSS sparkline (`--perf-height` custom property). The error log uses .NET 11 `Virtualize` with `SpacerElement="tr"` inside a `max-height` scrolling `.table-wrap`.
- Bootstrap is vendored under `wwwroot/lib/` (only `dist/css/bootstrap.min.css` is kept) and loaded with `OverrideHtmlAssetPlaceholders=true`; don't switch to a CDN.
- Visual identity lives in `wwwroot/css/app.css` (theme tokens, `prefers-color-scheme` dark mode) and `Pages/Home.razor.css` (scoped layout). Cluster colors use an inline `--group-hue` custom property assigned by cluster size; word opacity uses `--word-opacity` so selection dimming can still override it. Only Bootstrap CSS is vendored, so interactions are CSS-only (no collapse/tooltip JS). On narrow screens the error table becomes a card list via `data-label` attributes.
