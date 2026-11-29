using System.Text.Json;
using SpocOrbit.Platform.Application.Models.AuditNotifications;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Domain.Constants;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// GAP-08: reads a post-crawl run's selected modules and their recorded outcomes. Shared by the crawl report email (DG-ON-018) and the
/// post-runs API so both read <c>modules_json</c>/<c>results_json</c> the same way. Pure: no I/O.
/// </summary>
public static class PostCrawlOutcomes
{
    private const string NotStartedReason = "The analysis could not be started.";
    private const string RunFailedReason = "The analysis failed.";
    private const string CompletedWithErrorsReason = "Completed with errors.";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>DG-ON-018: the run's selected modules in run order, each with its recorded start outcome (null = never started).</summary>
    public static IReadOnlyList<(string Code, PostCrawlModuleOutcome? Outcome)> StartOutcomes(PostCrawlRunRow? postRun)
    {
        if (postRun is null)
        {
            return Array.Empty<(string, PostCrawlModuleOutcome?)>();
        }

        try
        {
            var modules = JsonSerializer.Deserialize<List<string>>(postRun.ModulesJson, Json) ?? new List<string>();
            var outcomes = string.IsNullOrWhiteSpace(postRun.ResultsJson)
                ? new List<PostCrawlModuleOutcome>()
                : JsonSerializer.Deserialize<List<PostCrawlModuleOutcome>>(postRun.ResultsJson, Json) ?? new List<PostCrawlModuleOutcome>();
            return modules.Select(code => (code, outcomes.LastOrDefault(o => o.Module == code))).ToList();
        }
        catch (JsonException)
        {
            return Array.Empty<(string, PostCrawlModuleOutcome?)>();
        }
    }

    /// <summary>
    /// GAP-08: every module in <see cref="PostCrawlModules.All"/> order with its status, reason and finish time. A started module is Done
    /// only when its own run (<paramref name="results"/>) says so; Skipped and start failures finish with the post-crawl run. Empty when
    /// the crawl has no post-crawl run.
    /// </summary>
    public static IReadOnlyList<CrawlPostRunModuleDto> BuildModules(PostCrawlRunRow? postRun, IReadOnlyList<CrawlModuleResultRow>? results)
    {
        if (postRun is null)
        {
            return Array.Empty<CrawlPostRunModuleDto>();
        }

        var selected = StartOutcomes(postRun).GroupBy(x => x.Code, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First().Outcome, StringComparer.Ordinal);
        var runs = (results ?? Array.Empty<CrawlModuleResultRow>()).GroupBy(r => r.Module, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        return PostCrawlModules.All.Select(code =>
        {
            if (!selected.TryGetValue(code, out var outcome))
            {
                return new CrawlPostRunModuleDto(code, PostCrawlModuleStatuses.NotSelected, null, null);
            }

            switch (outcome?.Outcome)
            {
                case PostCrawlModuleOutcome.Skipped:
                    return new CrawlPostRunModuleDto(code, PostCrawlModuleStatuses.Skipped, outcome!.Message, postRun.CompletedAt);
                case PostCrawlModuleOutcome.Failed:
                    return new CrawlPostRunModuleDto(code, PostCrawlModuleStatuses.Failed, outcome!.Message ?? NotStartedReason, postRun.CompletedAt);
                case PostCrawlModuleOutcome.Started:
                    return runs.TryGetValue(code, out var run)
                        ? FromModuleRun(code, run)
                        : new CrawlPostRunModuleDto(code, PostCrawlModuleStatuses.Processing, null, null);
                default:
                    return new CrawlPostRunModuleDto(code, PostCrawlModuleStatuses.Pending, null, null);
            }
        }).ToList();
    }

    /// <summary>
    /// GAP-38: the modules of the run whose status is Done (their own run completed), so their findings are complete for the crawl.
    /// Failed, Skipped, Processing, Pending and NotSelected modules are left out. Empty when the crawl has no post-crawl run.
    /// </summary>
    public static IReadOnlySet<string> FinishedModules(PostCrawlRunRow? postRun, IReadOnlyList<CrawlModuleResultRow>? results) =>
        BuildModules(postRun, results)
            .Where(m => m.Status == PostCrawlModuleStatuses.Done)
            .Select(m => m.Module)
            .ToHashSet(StringComparer.Ordinal);

    /// <summary>GAP-08: a started module's status from its own run; never reported Done before that run completes.</summary>
    private static CrawlPostRunModuleDto FromModuleRun(string code, CrawlModuleResultRow run) => run.Status switch
    {
        "Completed" => new CrawlPostRunModuleDto(code, PostCrawlModuleStatuses.Done, null, run.CompletedAt),
        "CompletedWithErrors" or "Partial" => new CrawlPostRunModuleDto(code, PostCrawlModuleStatuses.Done, CompletedWithErrorsReason, run.CompletedAt),
        "Failed" or "Cancelled" => new CrawlPostRunModuleDto(code, PostCrawlModuleStatuses.Failed, RunFailedReason, run.CompletedAt),
        _ => new CrawlPostRunModuleDto(code, PostCrawlModuleStatuses.Processing, null, null)
    };
}
