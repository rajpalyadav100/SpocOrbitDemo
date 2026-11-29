using System.Text;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Extraction;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.StructuredData;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Tests.TestSupport;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>BE-ON-009: tenant/audit scoping, run guards and idempotent submission, entity and finding persistence without duplicates on rerun, partial page
/// failure, retry of transient run failures and the issue status update (in-memory fakes, no DB or network).</summary>
public sealed class StructuredDataServiceTests
{
    private readonly Guid _org = Guid.NewGuid();
    private readonly Guid _site = Guid.NewGuid();
    private readonly Guid _job = Guid.NewGuid();
    private readonly Guid _user = Guid.NewGuid();
    private readonly FakeStructuredDataRepo _repo;
    private readonly FakeCrawlRunRepo _runs = new();
    private readonly FakeAuditIssueRunStatusRepo _runStatuses = new();

    public StructuredDataServiceTests() => _repo = new FakeStructuredDataRepo(_org, _site);

    private StructuredDataService Service(CrawlJobStatus status = CrawlJobStatus.Completed, StructuredDataOptions? options = null)
    {
        _runs.Jobs.Add(new CrawlJobRow { Id = _job, WebsiteId = _site, OrganizationId = _org, Status = (int)status });
        return new StructuredDataService(_repo, _runs, new FakeWebsiteRepo(_org, _site), options ?? new StructuredDataOptions(), new FixedClock(),
            NullLogger<StructuredDataService>.Instance, _runStatuses,
            new FakeIssueStatusService(_repo.ReviewStatuses, (rule, status) => _repo.SetRuleStatusAsync(_org, _site, rule, status).Result));
    }

    private Guid AddPage(string path, string body)
    {
        var url = "https://example.com" + path;
        var html = $"<html><head><title>t</title></head><body>{body}</body></html>";
        var facts = HtmlFactsExtractor.Extract(html, url, "text/html", null);
        var id = Guid.NewGuid();
        _repo.Facts.Add(new StructuredDataFactsRow { CrawlPageId = id, Url = url, StructuredDataJson = facts.StructuredDataJson });
        return id;
    }

    private const string ProductNameOnly = "<script type=\"application/ld+json\">{\"@context\":\"https://schema.org\",\"@type\":\"Product\",\"name\":\"A\"}</script>";

    private async Task<StructuredDataService> AnalyzedAsync(StructuredDataOptions? options = null)
    {
        var service = Service(options: options);
        await service.RunAsync(_org, _site, _job);
        (await service.ProcessPendingAsync(TimeSpan.FromMinutes(10))).Should().Be(1);
        return service;
    }

    [Fact]
    public async Task Run_AuditOfAnotherOrganization_OrOtherWebsite_IsNotFound()
    {
        AddPage("/a", ProductNameOnly);
        var service = Service();

        var otherOrg = () => service.RunAsync(Guid.NewGuid(), _site, _job);
        await otherOrg.Should().ThrowAsync<NotFoundException>();

        var foreignJob = Guid.NewGuid();
        _runs.Jobs.Add(new CrawlJobRow { Id = foreignJob, WebsiteId = Guid.NewGuid(), OrganizationId = _org, Status = (int)CrawlJobStatus.Completed });
        var otherSite = () => service.GetSummaryAsync(_org, _site, foreignJob);
        await otherSite.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Run_RequiresCompletedAuditWithFacts_AndIsIdempotentWhileInProgress()
    {
        var running = () => Service(CrawlJobStatus.Running).RunAsync(_org, _site, _job);
        await running.Should().ThrowAsync<ConflictException>();

        _runs.Jobs.Clear();
        var noFacts = () => Service().RunAsync(_org, _site, _job);
        await noFacts.Should().ThrowAsync<ConflictException>();

        AddPage("/a", ProductNameOnly);
        _runs.Jobs.Clear();
        var service = Service();
        var first = await service.RunAsync(_org, _site, _job);
        var second = await service.RunAsync(_org, _site, _job);

        first.AlreadyInProgress.Should().BeFalse();
        second.AlreadyInProgress.Should().BeTrue();
        second.RunId.Should().Be(first.RunId);
        _repo.Runs.Should().ContainSingle();
    }

    [Fact]
    public async Task Process_StoresEntitiesWithSeparateStatusesAndVersion_AndRerunDoesNotDuplicate()
    {
        var pageId = AddPage("/p", ProductNameOnly + "<div itemscope itemtype=\"https://schema.org/Person\"><span itemprop=\"name\">Ann</span></div>");
        var service = await AnalyzedAsync();

        _repo.Entities.Values.Should().HaveCount(2);
        var product = _repo.Entities.Values.Single(e => e.Row.SchemaType == "Product").Row;
        product.CrawlPageId.Should().Be(pageId);
        product.ParsingStatus.Should().Be((int)StructuredDataParsingStatus.Valid);
        product.ValidationStatus.Should().Be((int)StructuredDataValidationStatus.Warning);
        product.RichResultStatus.Should().Be((int)StructuredDataRichResult.NotEligible);
        product.ValidatorVersion.Should().Be(SchemaDefinitionVersion());
        _repo.Entities.Values.Select(e => e.Row.SourceFormat).Should().BeEquivalentTo("JsonLd", "Microdata");

        var findingsAfterFirst = _repo.Findings.Count;
        findingsAfterFirst.Should().BeGreaterThan(0);

        await service.RunAsync(_org, _site, _job);
        await service.ProcessPendingAsync(TimeSpan.FromMinutes(10));

        _repo.Entities.Should().HaveCount(2);
        _repo.Findings.Should().HaveCount(findingsAfterFirst);
    }

    [Fact]
    public async Task Process_OnePageFailing_StillCompletesTheAuditWithErrors()
    {
        var bad = AddPage("/bad", ProductNameOnly);
        AddPage("/good", ProductNameOnly.Replace("\"A\"", "\"B\""));
        _repo.FailUpsertForPage = bad;

        await AnalyzedAsync();

        _repo.Runs.Single().Status.Should().Be("CompletedWithErrors");
        _repo.Entities.Keys.Should().OnlyContain(k => k.Page != bad).And.HaveCount(1);
    }

    [Fact]
    public async Task Process_TransientRunFailure_IsRetriedThenFailsAfterMaxAttempts()
    {
        AddPage("/a", ProductNameOnly);
        var service = Service(options: new StructuredDataOptions { MaxAttempts = 2 });
        await service.RunAsync(_org, _site, _job);
        _repo.FailLoadingFacts = true;

        await service.ProcessPendingAsync(TimeSpan.FromMinutes(10));
        _repo.Runs.Single().Status.Should().Be("Pending");

        await service.ProcessPendingAsync(TimeSpan.FromMinutes(10));
        _repo.Runs.Single().Status.Should().Be("Failed");
        _repo.AttemptOf(_repo.Runs.Single().Id).Should().Be(2);
    }

    [Fact]
    public async Task Reads_BeforeAnyAnalysis_ReportNotEvaluated_AndAfterwardsGroupIssuesByRuleAndType()
    {
        AddPage("/a", ProductNameOnly);
        var service = Service();
        (await service.GetSummaryAsync(_org, _site, _job)).Status.Should().Be("NotEvaluated");

        await service.RunAsync(_org, _site, _job);
        await service.ProcessPendingAsync(TimeSpan.FromMinutes(10));

        var summary = await service.GetSummaryAsync(_org, _site, _job);
        summary.TotalEntities.Should().Be(1);
        summary.WarningEntities.Should().Be(1);
        summary.Disclaimer.Should().Contain("does not guarantee");
        summary.Sources.Should().ContainSingle().Which.Version.Should().Be(SchemaDefinitionVersion());

        var issues = await service.ListIssuesAsync(_org, _site, _job, new StructuredDataIssueFilter(null, "SD-007", "Product", null, null, null, null, false), 1, 10);
        issues.Items.Should().OnlyContain(i => i.RuleCode == "SD-007" && i.SchemaType == "Product");
        issues.TotalCount.Should().Be(1);
        (await service.ListIssuesAsync(_org, _site, _job, new StructuredDataIssueFilter(null, null, "Organization", null, null, null, null, false), 1, 10))
            .TotalCount.Should().Be(0);
    }

    [Fact]
    public async Task UpdateIssueStatus_AcceptsOpenAndIgnored_RejectsResolved_AndUnknownIssueIsNotFound()
    {
        AddPage("/a", ProductNameOnly);
        var service = await AnalyzedAsync();
        var issue = (await service.ListIssuesAsync(_org, _site, _job, new StructuredDataIssueFilter(null, "SD-007", null, null, null, null, null, false), 1, 10)).Items.Single();

        var ignored = await service.UpdateIssueStatusAsync(_org, _user, _site, _job, issue.Id, "Ignored");
        ignored.Status.Should().Be("Ignored");
        ignored.UpdatedFindings.Should().BeGreaterThan(0);
        (await service.ListIssuesAsync(_org, _site, _job, new StructuredDataIssueFilter(null, "SD-007", null, null, null, null, null, false), 1, 10))
            .Items.Single().Status.Should().Be("Ignored");

        var resolved = () => service.UpdateIssueStatusAsync(_org, _user, _site, _job, issue.Id, "Resolved");
        await resolved.Should().ThrowAsync<ValidationException>();
        var unknown = () => service.UpdateIssueStatusAsync(_org, _user, _site, _job, Guid.NewGuid(), "Open");
        await unknown.Should().ThrowAsync<NotFoundException>();
        var otherOrg = () => service.UpdateIssueStatusAsync(Guid.NewGuid(), _user, _site, _job, issue.Id, "Open");
        await otherOrg.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task UpdateIssueStatus_FixedIsUnified_IgnoredThisRunStaysPerAudit_AndNeitherResolvesFindings()
    {
        AddPage("/a", ProductNameOnly);
        var service = await AnalyzedAsync();
        var filter = new StructuredDataIssueFilter(null, "SD-007", null, null, null, null, null, false);
        var issue = (await service.ListIssuesAsync(_org, _site, _job, filter, 1, 10)).Items.Single();

        // GAP-18: Fixed is the unified (website-wide) status; the finding stays open, it is not a verified Resolved.
        var marked = await service.UpdateIssueStatusAsync(_org, _user, _site, _job, issue.Id, "Fixed");
        marked.Status.Should().Be("Fixed");
        _repo.Findings.Values.Where(f => f.RuleCode == "SD-007").Should().OnlyContain(f => f.Status == 0, "Fixed is an unverified claim, not a verified Resolved");
        (await service.ListIssuesAsync(_org, _site, _job, filter, 1, 10)).Items.Single().Status.Should().Be("Fixed");

        (await service.UpdateIssueStatusAsync(_org, _user, _site, _job, issue.Id, "IgnoredThisRun")).Status.Should().Be("IgnoredThisRun");
        (await service.GetIssueAsync(_org, _site, _job, issue.Id)).History.Should().Contain(h => h.AuditId == _job && h.Status == "IgnoredThisRun");

        (await service.UpdateIssueStatusAsync(_org, _user, _site, _job, issue.Id, "Open")).Status.Should().Be("Open");
        _runStatuses.Rows.Should().BeEmpty();
        (await service.ListIssuesAsync(_org, _site, _job, filter, 1, 10)).Items.Single().Status.Should().Be("Open");
    }

    // ---- GAP-07: CSV export ----

    private static readonly StructuredDataEntityFilter NoEntityFilter = new(null, null, null, null, null, null, false);

    [Fact]
    public async Task Export_Issues_RequiresAnalysis_FollowsTheListFilters_AndIsHeaderOnlyWhenNothingMatches()
    {
        AddPage("/a", ProductNameOnly);
        var notAnalyzed = () => Service().PrepareExportAsync(_org, _site, _job, StructuredDataExportScopes.Issues, Issues(null), NoEntityFilter);
        await notAnalyzed.Should().ThrowAsync<ConflictException>();

        _runs.Jobs.Clear();
        var service = await AnalyzedAsync();
        var lines = await ExportAsync(service, StructuredDataExportScopes.Issues, Issues("Product"));
        lines[0].Should().StartWith("Rule Code,Rule Name,Schema Type");
        lines.Skip(1).Should().ContainSingle().Which.Should().StartWith("SD-007,");

        (await ExportAsync(service, StructuredDataExportScopes.Issues, Issues("Organization"))).Should().ContainSingle("only the header row remains");
    }

    [Fact]
    public async Task Export_Entities_StreamsEveryBatch_AndEscapesFormulaCells()
    {
        for (var i = 0; i < 501; i++)
        {
            _repo.EntityRows.Add(new StructuredDataEntityRow
            {
                Id = Guid.NewGuid(), PageUrl = $"https://example.com/{i}", SchemaType = "Product", EntityName = i == 0 ? "=HYPERLINK(\"x\")" : "A",
                SourceFormat = "JsonLd", ValidatorVersion = "v1"
            });
        }

        var lines = await ExportAsync(Service(), StructuredDataExportScopes.Entities, Issues(null));

        lines.Should().HaveCount(502, "a header plus every row across two batches of 500");
        lines[0].Should().StartWith("Page URL,Schema Type,Entity Name");
        lines[1].Should().Contain("\"'=HYPERLINK(\"\"x\"\")\"");
    }

    [Fact]
    public async Task Export_UnknownScope_IsInvalid_AndAuditOfAnotherOrganizationIsNotFound()
    {
        var service = Service();
        var bogus = () => service.PrepareExportAsync(_org, _site, _job, "pages", Issues(null), NoEntityFilter);
        await bogus.Should().ThrowAsync<ValidationException>();
        var otherOrg = () => service.PrepareExportAsync(Guid.NewGuid(), _site, _job, StructuredDataExportScopes.Entities, Issues(null), NoEntityFilter);
        await otherOrg.Should().ThrowAsync<NotFoundException>();
    }

    private static StructuredDataIssueFilter Issues(string? schemaType) => new(null, "SD-007", schemaType, null, null, null, null, false);

    private async Task<string[]> ExportAsync(StructuredDataService service, string scope, StructuredDataIssueFilter issues)
    {
        var export = await service.PrepareExportAsync(_org, _site, _job, scope, issues, NoEntityFilter);
        using var ms = new MemoryStream();
        await export.WriteAsync(ms, CancellationToken.None);
        return Encoding.UTF8.GetString(ms.ToArray()).Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
    }

    private static string SchemaDefinitionVersion() => SpocOrbit.Platform.Application.Seo.StructuredData.SchemaDefinitionCatalog.Version;
}
