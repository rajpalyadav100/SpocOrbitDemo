using System.Diagnostics;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Monitoring;
using SpocOrbit.Platform.Application.Problems;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>DG-MON-001: classifies every finding from a completed crawl against the previous
/// completed crawl for the same website. Purely additive/informational — never touches FindingStatus
/// (that stays gated behind DG-FIX-002 verification); this only records what changed.</summary>
public sealed class RegressionEngineService : IRegressionEngine
{
    private readonly ICrawlComparisonRepository _comparisons;
    private readonly ICrawlJobRepository _jobs;
    private readonly IWebsiteRepository _websites;
    private readonly IProblemSummaryCache _summaryCache;
    private readonly ProblemsOptions _problemsOptions;
    private readonly ILogger<RegressionEngineService> _logger;

    public RegressionEngineService(ICrawlComparisonRepository comparisons, ICrawlJobRepository jobs,
        IWebsiteRepository websites, IProblemSummaryCache summaryCache, ProblemsOptions problemsOptions,
        ILogger<RegressionEngineService> logger)
    {
        _comparisons = comparisons;
        _jobs = jobs;
        _websites = websites;
        _summaryCache = summaryCache;
        _problemsOptions = problemsOptions;
        _logger = logger;
    }

    public async Task RunComparisonAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default,
        IReadOnlySet<string>? finishedModules = null)
    {
        try
        {
            var currentJob = await _jobs.GetAsync(organizationId, crawlJobId, ct);
            if (currentJob is null)
            {
                _logger.LogWarning("Regression engine: crawl job {JobId} not found, skipping comparison", crawlJobId);
                return;
            }

            var current = await _comparisons.GetCurrentFindingsAsync(organizationId, websiteId, crawlJobId, ct);
            var previousComparison = await _comparisons.GetPreviousComparisonAsync(organizationId, websiteId, crawlJobId, ct);

            var items = new List<ComparisonItemRow>();
            bool isBaseline;

            if (previousComparison is null)
            {
                // No usable prior comparison: first crawl ever, or the first since this feature went
                // live. Everything found now is Baseline, never New — acceptance criteria: existing
                // technical debt at the start of monitoring is never presented as a regression.
                isBaseline = true;
                items.AddRange(current.Select(f => ToItem(f, ComparisonClassification.Baseline)));
            }
            else
            {
                isBaseline = false;
                var previousItems = await _comparisons.GetActiveItemsAsync(previousComparison.Id, ct);
                var previousFingerprints = previousItems.Select(i => i.Fingerprint).ToHashSet(StringComparer.Ordinal);
                var currentFingerprints = current.Select(f => f.Fingerprint).ToHashSet(StringComparer.Ordinal);

                // first_seen_at is immutable (set once at INSERT, never touched by later upserts —
                // see seo_findings/a11y_findings upsert SQL), so it reliably tells us whether a
                // fingerprint absent from the previous comparison is genuinely new or a comeback.
                var currentJobStartedAt = currentJob.StartedAt ?? currentJob.RequestedAt;

                foreach (var f in current)
                {
                    if (previousFingerprints.Contains(f.Fingerprint))
                    {
                        items.Add(ToItem(f, ComparisonClassification.Unchanged));
                    }
                    else if (f.FirstSeenAt >= currentJobStartedAt)
                    {
                        items.Add(ToItem(f, ComparisonClassification.New));
                    }
                    else
                    {
                        items.Add(ToItem(f, ComparisonClassification.Regressed));
                    }
                }

                // BE-PROB-001: a problem that is no longer detected is only Resolved when its page was checked
                // again in this crawl; otherwise we don't know, so it stays NotRechecked (for a bounded number of crawls).
                var absent = previousItems.Where(p => !currentFingerprints.Contains(p.Fingerprint)).ToList();

                // GAP-38: an SEO finding of a post-crawl module that did not finish is missing because the module did not run to the
                // end, not because it was fixed. Keep it open (Unchanged) so it neither resolves now nor shows as Regressed next crawl.
                bool IsHeld(ComparisonItemRow p) =>
                    finishedModules is not null && p.Source == "Seo" && PostCrawlModules.IsHeld(p.RuleCode, finishedModules);
                items.AddRange(absent.Where(IsHeld).Select(p => ToAbsentItem(p, ComparisonClassification.Unchanged)));
                absent.RemoveAll(IsHeld);
                var states = absent.Count == 0
                    ? new Dictionary<(string, Guid), AbsentFindingStateRow>()
                    : (await _comparisons.GetAbsentFindingStatesAsync(organizationId, websiteId, crawlJobId, absent, ct))
                        .ToDictionary(s => (s.Source, s.FindingId));

                foreach (var p in absent)
                {
                    states.TryGetValue((p.Source, p.FindingId), out var state);
                    if (state is { PageRechecked: true })
                    {
                        items.Add(ToAbsentItem(p, ComparisonClassification.Resolved));
                    }
                    else if ((state?.NotRecheckedCrawls ?? 0) + 1 <= _problemsOptions.NotRecheckedMaxCrawls)
                    {
                        items.Add(ToAbsentItem(p, ComparisonClassification.NotRechecked));
                    }
                    // else: unchecked for too long — it leaves the comparison set and the current problems.
                }
            }

            var saved = await _comparisons.SaveAsync(organizationId, websiteId, crawlJobId,
                previousComparison?.CrawlJobId, isBaseline, items, ct);

            await ClassifyProblemsAsync(organizationId, websiteId, crawlJobId, saved.Id, items, ct);

            _logger.LogInformation(
                "Comparison for job {JobId}: baseline={Baseline} new={New} resolved={Resolved} unchanged={Unchanged} regressed={Regressed}",
                crawlJobId, isBaseline, saved.NewCount, saved.ResolvedCount, saved.UnchangedCount, saved.RegressedCount);
        }
        catch (Exception ex)
        {
            // A comparison failure must never fail the crawl job that already completed successfully.
            _logger.LogWarning(ex, "Regression engine comparison failed for job {JobId}", crawlJobId);
        }
    }

    /// <summary>BE-PROB-001: writes the comparison's classification onto the findings so the dashboard can read it
    /// directly. Its own failure handling keeps a problem-state failure from hiding that the comparison itself was saved.</summary>
    private async Task ClassifyProblemsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid comparisonId,
        IReadOnlyList<ComparisonItemRow> items, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            await _comparisons.ApplyProblemStateAsync(organizationId, websiteId, crawlJobId, comparisonId, ct);
            sw.Stop();

            foreach (var group in items.GroupBy(i => i.Classification))
                ProblemMetrics.RecordClassifier(sw.ElapsedMilliseconds, group.Key, group.Count());

            _summaryCache.EvictOrganization(organizationId);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            ProblemMetrics.RecordClassifierFailed();
            _logger.LogWarning(ex, "Problem classification failed for job {JobId}; the comparison itself was saved", crawlJobId);
        }
    }

    private static ComparisonItemRow ToAbsentItem(ComparisonItemRow previous, ComparisonClassification classification) => new()
    {
        Source = previous.Source, FindingId = previous.FindingId, Fingerprint = previous.Fingerprint,
        RuleCode = previous.RuleCode, Classification = classification.ToString(), Severity = previous.Severity
    };

    private static ComparisonItemRow ToItem(CurrentFindingRow f, ComparisonClassification classification) => new()
    {
        Source = f.Source, FindingId = f.FindingId, Fingerprint = f.Fingerprint, RuleCode = f.RuleCode,
        Classification = classification.ToString(), Severity = f.Severity
    };

    public async Task<ComparisonSummaryDto?> GetLatestAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default)
    {
        _ = await _websites.GetAsync(organizationId, websiteId, ct)
            ?? throw new NotFoundException("Website", websiteId);

        var row = await _comparisons.GetLatestAsync(organizationId, websiteId, ct);
        return row is null ? null : ToDto(row);
    }

    public async Task<IReadOnlyList<ComparisonSummaryDto>> GetHistoryAsync(Guid organizationId, Guid websiteId,
        int limit, CancellationToken ct = default)
    {
        _ = await _websites.GetAsync(organizationId, websiteId, ct)
            ?? throw new NotFoundException("Website", websiteId);

        var rows = await _comparisons.ListHistoryAsync(organizationId, websiteId, limit, ct);
        return rows.Select(ToDto).ToList();
    }

    public async Task<ComparisonDetailDto> GetDetailAsync(Guid organizationId, Guid websiteId, Guid comparisonId,
        string? classification, CancellationToken ct = default)
    {
        _ = await _websites.GetAsync(organizationId, websiteId, ct)
            ?? throw new NotFoundException("Website", websiteId);

        var row = await _comparisons.GetByIdAsync(organizationId, comparisonId, ct)
            ?? throw new NotFoundException("CrawlComparison", comparisonId);

        var items = await _comparisons.GetItemsAsync(comparisonId, classification, ct);
        var itemDtos = items.Select(i => new ComparisonItemDto(i.Source, i.FindingId, i.Fingerprint, i.RuleCode, i.Classification)).ToList();

        return new ComparisonDetailDto(ToDto(row), itemDtos);
    }

    private static ComparisonSummaryDto ToDto(ComparisonSummaryRow r) => new(
        r.Id, r.CrawlJobId, r.PreviousCrawlJobId, r.IsBaseline,
        r.NewCount, r.ResolvedCount, r.UnchangedCount, r.RegressedCount, r.BaselineCount, r.CreatedAt);
}
