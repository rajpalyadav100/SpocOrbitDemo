using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

/// <summary>
/// DG-GAP-04B: the SEO finding upsert against a real SQL Server (skipped unless SPOCORBIT_TEST_SQLSERVER is set). <c>MERGE … WITH (HOLDLOCK)</c> on the
/// unique index <c>ux_seo_findings_fingerprint (website_id, fingerprint)</c> must keep one row per finding, both on a re-crawl and when post-crawl
/// modules write the same finding concurrently.
/// </summary>
[Collection(LiveSqlServerCollection.Name)]
public sealed class SeoFindingUpsertLiveSqlTests
{
    private readonly LiveSqlServerFixture _db;

    public SeoFindingUpsertLiveSqlTests(LiveSqlServerFixture db) => _db = db;

    private Task UpsertAsync(SeededTenant t, string fingerprint, int severity = 1, string description = "Missing title") =>
        _db.SeoFindings.UpsertAsync(t.OrganizationId, t.WebsiteId, t.CrawlJobId, "META-001", 0, severity,
            "https://example.com/page", null, description, fingerprint);

    private Task<int> CountAsync(SeededTenant t, string fingerprint) =>
        _db.ScalarAsync<int>("SELECT COUNT(*) FROM dbo.seo_findings WHERE website_id = @site AND fingerprint = @fp",
            ("@site", t.WebsiteId), ("@fp", fingerprint));

    [SqlServerFact]
    public async Task UpsertAsync_SameFingerprintTwice_KeepsOneRowAndUpdatesIt()
    {
        var t = await _db.SeedTenantAsync();
        var fingerprint = "gap04-" + Guid.NewGuid().ToString("N");

        await UpsertAsync(t, fingerprint);
        await UpsertAsync(t, fingerprint, severity: 2, description: "Title is empty");

        (await CountAsync(t, fingerprint)).Should().Be(1, "a re-crawl updates the existing finding");
        (await _db.ScalarAsync<int>("SELECT severity FROM dbo.seo_findings WHERE website_id = @site AND fingerprint = @fp",
            ("@site", t.WebsiteId), ("@fp", fingerprint))).Should().Be(2);
    }

    [SqlServerFact]
    public async Task UpsertAsync_ConcurrentWritersOfTheSameFingerprint_CreateOneRowWithoutDuplicateKeyErrors()
    {
        var t = await _db.SeedTenantAsync();
        var fingerprint = "gap04-" + Guid.NewGuid().ToString("N");

        await FluentActions.Awaiting(() => Task.WhenAll(Enumerable.Range(0, 10).Select(_ => UpsertAsync(t, fingerprint))))
            .Should().NotThrowAsync("HOLDLOCK serialises the MERGE, so no writer hits the unique index");

        (await CountAsync(t, fingerprint)).Should().Be(1);
    }
}
