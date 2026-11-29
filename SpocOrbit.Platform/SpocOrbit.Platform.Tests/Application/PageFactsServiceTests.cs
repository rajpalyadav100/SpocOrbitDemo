using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Extraction;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.PageFacts;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Tests.TestSupport;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>DG-ON-003: tenant scoping, start-extraction guards, summary maths, and extraction failure isolation (in-memory fakes).</summary>
public sealed class PageFactsServiceTests
{
    private readonly Guid _org = Guid.NewGuid();
    private readonly Guid _site = Guid.NewGuid();
    private readonly Guid _audit = Guid.NewGuid();
    private readonly FakePageFactsRepo _repo = new();
    private readonly FakeCrawlRunRepo _runs = new();

    private PageFactsService Service(CrawlJobStatus status = CrawlJobStatus.Completed)
    {
        _runs.Jobs.Add(new CrawlJobRow { Id = _audit, WebsiteId = _site, OrganizationId = _org, Status = (int)status });
        return new PageFactsService(_repo, _runs, new FakeWebsiteRepo(_org, _site), new FixedClock());
    }

    [Fact]
    public async Task Reads_AreTenantAndWebsiteScoped_OtherTenantOrWebsiteGets404()
    {
        var svc = Service();

        await svc.Invoking(s => s.GetSummaryAsync(Guid.NewGuid(), _site, _audit)).Should().ThrowAsync<NotFoundException>();
        await svc.Invoking(s => s.GetSummaryAsync(_org, Guid.NewGuid(), _audit)).Should().ThrowAsync<NotFoundException>();
        await svc.Invoking(s => s.GetSummaryAsync(_org, _site, Guid.NewGuid())).Should().ThrowAsync<NotFoundException>();
        await svc.Invoking(s => s.GetAsync(_org, _site, _audit, Guid.NewGuid())).Should().ThrowAsync<NotFoundException>(); // page not in audit
    }

    [Fact]
    public async Task Start_RejectsAnAuditThatIsNotCompleted_AndADuplicateActiveSubmission()
    {
        await Service(CrawlJobStatus.Running).Invoking(s => s.StartExtractionAsync(_org, _site, _audit, false))
            .Should().ThrowAsync<ConflictException>();

        _runs.Jobs.Clear();
        _repo.Pending = 3;
        await Service().Invoking(s => s.StartExtractionAsync(_org, _site, _audit, false))
            .Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task Start_QueuesEligiblePages()
    {
        _repo.EnqueueResult = (10, 7);

        var r = await Service().StartExtractionAsync(_org, _site, _audit, retryFailedOnly: true);

        r.Status.Should().Be("Queued");
        (r.TotalPages, r.EligiblePages).Should().Be((10, 7));
        _repo.LastRetryFailedOnly.Should().BeTrue();
    }

    [Fact]
    public async Task Summary_SplitsExtractedPartialAndFailed_FromPersistedCounts()
    {
        _repo.Counts = new PageFactsCountsRow { TotalPages = 100, Completed = 90, Partial = 10, Failed = 5, Skipped = 5, TotalImages = 7, TotalLinks = 9 };

        var s = await Service().GetSummaryAsync(_org, _site, _audit);

        (s.ExtractedPages, s.PartialPages, s.FailedPages, s.HtmlPages).Should().Be((80, 10, 5, 90));
        s.Status.Should().Be("Completed");
        s.CoveragePercentage.Should().Be(90);
    }

    [Fact]
    public async Task Record_PersistsFacts_AndNeverThrowsWhenPersistenceFails()
    {
        var ext = new PageFactsExtractionService(_repo, new FakeWebsiteRepo(_org, _site), new NoFetchers(), new CrawlerOptions(),
            new FixedClock(), NullLogger<PageFactsExtractionService>.Instance);
        var page = Guid.NewGuid();

        await ext.RecordAsync(page, new FetchedPage("https://example.com/", 200, "<title>T</title>", null, ContentType: "text/html"));
        _repo.Upserts.Should().ContainSingle(u => u.Page == page && u.Facts.Status == ExtractionStatus.Completed && u.Facts.PageTitle == "T");

        _repo.ThrowOnUpsert = true;
        await ext.Invoking(e => e.RecordAsync(page, new FetchedPage("https://example.com/", 200, "<title>T</title>", null)))
            .Should().NotThrowAsync();
    }

    [Fact]
    public async Task ProcessPending_OnePageFailing_DoesNotStopTheRest()
    {
        var bad = new PageFactsWorkItem { CrawlPageId = Guid.NewGuid(), OrganizationId = _org, WebsiteId = _site, Url = "https://example.com/bad" };
        var good = new PageFactsWorkItem { CrawlPageId = Guid.NewGuid(), OrganizationId = _org, WebsiteId = _site, Url = "https://example.com/good" };
        _repo.Claimable.AddRange(new[] { bad, good });
        var ext = new PageFactsExtractionService(_repo, new FakeWebsiteRepo(_org, _site), new ScriptedFetchers(), new CrawlerOptions(),
            new FixedClock(), NullLogger<PageFactsExtractionService>.Instance);

        var processed = await ext.ProcessPendingAsync(10, TimeSpan.FromMinutes(5));

        processed.Should().Be(2);
        _repo.Upserts.Single(u => u.Page == bad.CrawlPageId).Facts.Status.Should().Be(ExtractionStatus.Failed);
        _repo.Upserts.Single(u => u.Page == good.CrawlPageId).Facts.Status.Should().Be(ExtractionStatus.Completed);
    }

    // ---- fakes ----
    private sealed class NoFetchers : IPageFetcherResolver
    {
        public IPageFetcher Resolve(WebsiteRenderMode mode) => throw new NotSupportedException();
    }

    private sealed class ScriptedFetchers : IPageFetcherResolver, IPageFetcher
    {
        public IPageFetcher Resolve(WebsiteRenderMode mode) => this;
        public Task<FetchedPage> FetchAsync(string url, CancellationToken ct = default) =>
            url.EndsWith("/bad") ? throw new InvalidOperationException("boom")
                : Task.FromResult(new FetchedPage(url, 200, "<title>Ok</title>", null, ContentType: "text/html"));
    }

    private sealed class FakePageFactsRepo : IPageFactsRepository
    {
        public int Pending;
        public bool ThrowOnUpsert;
        public bool LastRetryFailedOnly;
        public (int, int) EnqueueResult = (0, 0);
        public PageFactsCountsRow Counts = new();
        public readonly List<PageFactsWorkItem> Claimable = new();
        public readonly List<(Guid Page, ExtractedPageFacts Facts)> Upserts = new();

        public Task UpsertAsync(Guid crawlPageId, ExtractedPageFacts facts, DateTimeOffset now, CancellationToken ct = default)
        {
            if (ThrowOnUpsert) throw new InvalidOperationException("db down");
            Upserts.Add((crawlPageId, facts));
            return Task.CompletedTask;
        }

        public Task<(int TotalPages, int EligiblePages)> EnqueueAsync(Guid o, Guid w, Guid j, bool retryFailedOnly, DateTimeOffset now, CancellationToken ct = default)
        {
            LastRetryFailedOnly = retryFailedOnly;
            return Task.FromResult(EnqueueResult);
        }

        public Task<int> CountPendingAsync(Guid o, Guid w, Guid j, CancellationToken ct = default) => Task.FromResult(Pending);

        public Task<IReadOnlyList<PageFactsWorkItem>> ClaimPendingAsync(int batchSize, DateTimeOffset now, DateTimeOffset leaseCutoff, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PageFactsWorkItem>>(Claimable.ToList());

        public Task<PageFactsCountsRow> GetCountsAsync(Guid o, Guid w, Guid j, CancellationToken ct = default) => Task.FromResult(Counts);
        public Task<(PageFactsOverviewRow Counts, IReadOnlyList<PageFactsLanguageRow> Languages)> GetOverviewAsync(Guid o, Guid w, Guid j, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<(IReadOnlyList<PageFactListRow> Items, long TotalCount)> ListAsync(Guid o, Guid w, Guid j, PageFactListFilter f, PageRequest p, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<PageFactDetailRow?> GetAsync(Guid o, Guid w, Guid j, Guid page, CancellationToken ct = default) => Task.FromResult<PageFactDetailRow?>(null);
        public Task<(IReadOnlyList<PageFactElementRow> Items, long TotalCount)> ListElementsAsync(Guid o, Guid w, Guid j, string type, string? search, PageRequest p, CancellationToken ct = default) => throw new NotSupportedException();
    }
}
