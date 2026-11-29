using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.Seo;
using SpocOrbit.Platform.Application.Models.Verification;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo;
using SpocOrbit.Platform.Application.Verification;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Tests.TestSupport;

// In-memory fakes shared by the BE-FIX-002 tests (the repo uses no mocking library).

internal sealed class FakeRunRepo : IVerificationRunRepository
{
    public List<VerificationRunRow> Runs { get; } = new();
    public List<RunCompletion> Completions { get; } = new();
    public List<(Guid RunId, int Attempt)> Requeued { get; } = new();
    public int RequestCount { get; set; }
    public ResolutionEffect CompleteResult { get; set; } = ResolutionEffect.Resolved;

    public Task<VerificationRunRow?> GetByIdAsync(Guid organizationId, Guid runId, CancellationToken ct = default) =>
        Task.FromResult(Runs.FirstOrDefault(r => r.OrganizationId == organizationId && r.Id == runId));

    public Task<VerificationRunRow?> GetByIdempotencyKeyAsync(Guid organizationId, Guid userId, string key, CancellationToken ct = default) =>
        Task.FromResult(Runs.FirstOrDefault(r => r.OrganizationId == organizationId && r.RequestedByUserId == userId && r.IdempotencyKey == key));

    public Task<VerificationRunRow?> GetActiveAsync(Guid organizationId, Guid websiteId, string fingerprint, CancellationToken ct = default) =>
        Task.FromResult(Runs.FirstOrDefault(r => r.OrganizationId == organizationId && r.WebsiteId == websiteId && r.Fingerprint == fingerprint
                                                 && !VerificationRunStatus.IsFinal(r.Status)));

    public Task<VerificationRunRow?> TryCreateAsync(NewVerificationRun run, CancellationToken ct = default)
    {
        var row = new VerificationRunRow
        {
            Id = Guid.NewGuid(), OrganizationId = run.OrganizationId, WebsiteId = run.WebsiteId, Source = run.Source, FindingId = run.FindingId,
            Fingerprint = run.Fingerprint, RuleCode = run.RuleCode, Strategy = run.Strategy, RuleVersion = run.RuleVersion, Url = run.Url,
            Status = VerificationRunStatus.Queued, Phase = VerificationPhase.Queued, RequestedByUserId = run.RequestedByUserId,
            IdempotencyKey = run.IdempotencyKey, MaxAttempts = run.MaxAttempts, BeforeSnapshot = run.BeforeSnapshotJson,
            CreatedAt = DateTimeOffset.UtcNow, ExpiresAt = run.ExpiresAt
        };
        Runs.Add(row);
        return Task.FromResult<VerificationRunRow?>(row);
    }

    public Task<(IReadOnlyList<VerificationRunRow> Items, long TotalCount)> ListForProblemAsync(Guid organizationId, Guid websiteId,
        string fingerprint, PageRequest page, CancellationToken ct = default)
    {
        var items = Runs.Where(r => r.OrganizationId == organizationId && r.WebsiteId == websiteId && r.Fingerprint == fingerprint).ToList();
        return Task.FromResult(((IReadOnlyList<VerificationRunRow>)items, (long)items.Count));
    }

    public Task<int> CountRequestsAsync(Guid organizationId, Guid? websiteId, DateTimeOffset since, CancellationToken ct = default) =>
        Task.FromResult(RequestCount);

    public Task<int> ExpireOverdueAsync(DateTimeOffset now, CancellationToken ct = default) => Task.FromResult(0);
    public Task<VerificationRunRow?> ClaimNextAsync(DateTimeOffset now, TimeSpan lease, CancellationToken ct = default) => Task.FromResult<VerificationRunRow?>(null);

    public Task<bool> UpdatePhaseAsync(Guid runId, int attempt, string phase, TimeSpan lease, DateTimeOffset now, CancellationToken ct = default) =>
        Task.FromResult(true);

    public Task<bool> RequeueAsync(Guid runId, int attempt, CancellationToken ct = default)
    {
        Requeued.Add((runId, attempt));
        return Task.FromResult(true);
    }

    public Task<ResolutionEffect> CompleteAsync(RunCompletion completion, CancellationToken ct = default)
    {
        Completions.Add(completion);
        return Task.FromResult(CompleteResult);
    }
}

/// <summary>Records what the executor hands over; the real effect on the problem is one SQL transaction tested by hand.</summary>
internal sealed class FakeResolution : IProblemResolutionService
{
    public List<(string Outcome, string? Reason, string? CacheHint)> Applied { get; } = new();

    public Task<ResolutionEffect> ApplyRunResultAsync(VerificationRunRow run, string outcome, string? reason, string? message,
        string afterSnapshotJson, string? cacheHint, CancellationToken ct = default)
    {
        Applied.Add((outcome, reason, cacheHint));
        return Task.FromResult(ResolutionEffect.None);
    }

    public Task RejectDirectResolveAsync(Guid organizationId, Guid userId, ProblemSource source, Guid findingId, CancellationToken ct = default) =>
        throw new NotSupportedException();
}

internal sealed class FakeFetcherResolver : IPageFetcherResolver, IPageFetcher
{
    private readonly FetchedPage _page;
    public FakeFetcherResolver(FetchedPage page) => _page = page;
    public IPageFetcher Resolve(WebsiteRenderMode mode) => this;
    public Task<FetchedPage> FetchAsync(string url, CancellationToken ct = default) => Task.FromResult(_page);
}

internal sealed class FakeSeoEngine : ISeoRuleEngine
{
    private readonly string[] _foundRuleCodes;
    public FakeSeoEngine(params string[] foundRuleCodes) => _foundRuleCodes = foundRuleCodes;

    public IReadOnlyList<RuleFinding> Evaluate(SeoPageContext page) =>
        _foundRuleCodes.Select(c => new RuleFinding(c, SeoCategory.Content, SeoSeverity.Warning, page.RequestedUrl, null, "d")).ToList();

    public string Fingerprint(RuleFinding finding) => finding.RuleCode + "|" + finding.Url;
}

internal sealed class FakeAxeRenderer : IBrowserPageRenderer
{
    private readonly string? _json;
    private readonly Exception? _error;
    public FakeAxeRenderer(string json) => _json = json;
    public FakeAxeRenderer(Exception error) => _error = error;

    public Task<RenderedResult> RenderAsync(string url, CancellationToken ct = default) => throw new NotSupportedException();

    public Task<string> RunAccessibilityScanAsync(string url, CancellationToken ct = default) =>
        _error is null ? Task.FromResult(_json!) : Task.FromException<string>(_error);
}
