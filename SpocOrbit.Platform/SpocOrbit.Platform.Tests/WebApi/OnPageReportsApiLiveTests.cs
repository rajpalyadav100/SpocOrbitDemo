using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Tests.Infrastructure;
using Xunit;

namespace SpocOrbit.Platform.Tests.WebApi;

/// <summary>The real API in memory against the throwaway database (skipped unless SPOCORBIT_TEST_SQLSERVER is set).</summary>
public sealed class LiveApiFactory : WebApplicationFactory<Program>
{
    public const string SigningKey = "integration-test-signing-key-0123456789ABCDEF";

    // The API reads some settings (JWT key, worker switches) while the host is being composed, before a factory's in-memory overrides apply, and the
    // appsettings files point at the developer's real database. Environment variables are part of the configuration from the start, so they are used
    // here to guarantee the throwaway database and the signing key; they are restored when the factory is disposed.
    private readonly Dictionary<string, string?> _previous = new();

    public LiveApiFactory(string connectionString)
    {
        foreach (var (name, value) in new Dictionary<string, string>
                 {
                     ["Database__ConnectionString"] = connectionString,
                     ["Database__RunMigrationsOnStartup"] = "false", // the fixture already migrated the throwaway database
                     ["Jwt__SigningKey"] = SigningKey,
                     ["RateLimiting__Enabled"] = "false",
                     ["OnPageReports__Worker__Enabled"] = "false",   // the tests drive generation through the service, deterministically
                     ["Audit__Maintenance__Enabled"] = "false",
                     ["Email__Enabled"] = "false"
                 })
        {
            _previous[name] = Environment.GetEnvironmentVariable(name);
            Environment.SetEnvironmentVariable(name, value);
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.UseEnvironment("Development");

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        foreach (var (name, value) in _previous) Environment.SetEnvironmentVariable(name, value);
    }
}

/// <summary>Needs a real SQL Server (see <see cref="SqlServerFactAttribute"/>) and the installed Playwright Chromium: set SPOCORBIT_TEST_BROWSER=1 to run it.</summary>
public sealed class BrowserFactAttribute : FactAttribute
{
    public BrowserFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(LiveSqlServerFixture.EnvironmentVariable)))
            Skip = $"Live SQL Server test: set {LiveSqlServerFixture.EnvironmentVariable} to run it.";
        else if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SPOCORBIT_TEST_BROWSER")))
            Skip = "PDF test: install the Playwright browser and set SPOCORBIT_TEST_BROWSER=1 to run it.";
    }
}

/// <summary>
/// DG-ON-014 API tests over HTTP: authentication and roles, tenant isolation (another tenant's report/export is 404), validation (422), idempotent creation,
/// pagination/filter/sort, preview and sections, cancel and overview, export request/status/download headers, archive and share rules.
/// </summary>
[Collection(LiveSqlServerCollection.Name)]
public sealed class OnPageReportsApiLiveTests : IDisposable
{
    private const string Reports = "/api/v1/on-page-seo/reports";
    private const string Exports = "/api/v1/on-page-seo/exports";

    private readonly LiveSqlServerFixture _db;
    private readonly Lazy<LiveApiFactory> _factory;

    public OnPageReportsApiLiveTests(LiveSqlServerFixture db)
    {
        _db = db;
        _factory = new Lazy<LiveApiFactory>(() => new LiveApiFactory(db.ConnectionString)); // not booted when the tests are skipped
    }

    public void Dispose()
    {
        if (_factory.IsValueCreated) _factory.Value.Dispose();
    }

    // ---------------- helpers ----------------

    private static string Token(Guid user, Guid org, string role, string? email = null)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.ToString()), new Claim(ClaimTypes.Email, email ?? $"{user:N}@example.com"),
            new Claim(ClaimConstants.OrganizationId, org.ToString()), new Claim(ClaimTypes.Role, role)
        };
        var jwt = new JwtSecurityToken("spocorbit.spocdev", "spocorbit.clients", claims, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddHours(1),
            new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(LiveApiFactory.SigningKey)), SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(jwt);
    }

    private HttpClient Client(Guid org, string role = "Member", Guid? user = null)
    {
        var userId = user ?? Guid.NewGuid();
        // A signed-in user exists: usage events reference users (a foreign key), exactly as in production. Members seeded by a test already exist.
        _db.ExecuteAsync(
            "IF NOT EXISTS (SELECT 1 FROM dbo.users WHERE id = @u) INSERT INTO dbo.users (id, email, normalized_email, password_hash, display_name) VALUES (@u, @e, UPPER(@e), N'x', N'Test user')",
            ("@u", userId), ("@e", $"{userId:N}@example.com")).GetAwaiter().GetResult();
        var client = _factory.Value.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token(userId, org, role));
        return client;
    }

    private static object Config(SeededTenant t, string type = "FullOnPage", string format = "Csv", string[]? sections = null, string name = "API audit report") =>
        new { websiteId = t.WebsiteId, auditRunId = t.SnapshotId, name, reportType = type, sections, format };

    private static async Task<JsonElement> PayloadAsync(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("payload").Clone();
    }

    private static HttpRequestMessage Post(string url, object body, string? idempotencyKey = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
        if (idempotencyKey is not null) request.Headers.Add("Idempotency-Key", idempotencyKey);
        return request;
    }

    private async Task<Guid> CreateReportAsync(HttpClient client, SeededTenant t, string key, string type = "FullOnPage", string[]? sections = null, string name = "API audit report")
    {
        var response = await client.SendAsync(Post(Reports, Config(t, type, sections: sections, name: name), key));
        response.StatusCode.Should().Be(HttpStatusCode.Accepted, await response.Content.ReadAsStringAsync());
        return (await PayloadAsync(response)).GetProperty("id").GetGuid();
    }

    // ---------------- authentication ----------------

    [SqlServerFact]
    public async Task EveryReportAndExportRoute_RejectsAnonymousCallers_AndDeleteNeedsAnAdmin()
    {
        var t = await _db.SeedTenantAsync();
        var anonymous = _factory.Value.CreateClient();
        var id = Guid.NewGuid();

        foreach (var url in new[] { $"{Reports}/types", $"{Reports}/configuration", Reports, $"{Reports}/overview", $"{Reports}/{id}", $"{Reports}/{id}/status", $"{Reports}/{id}/preview",
                     $"{Reports}/{id}/download", Exports, $"{Exports}/history", $"{Exports}/{id}", $"{Exports}/{id}/status", $"{Exports}/{id}/download" })
        {
            (await anonymous.GetAsync(url)).StatusCode.Should().Be(HttpStatusCode.Unauthorized, url);
        }
        (await anonymous.SendAsync(Post($"{Reports}/validate", Config(t)))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anonymous.SendAsync(Post($"{Reports}/{id}/exports", new { format = "Csv" }))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anonymous.DeleteAsync($"{Exports}/{id}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // a signed-in Member may read and request, but not delete
        (await Client(t.OrganizationId, "Member").DeleteAsync($"{Exports}/{id}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // ---------------- reports ----------------

    [SqlServerFact]
    public async Task Reports_Types_Configuration_Validation_Create_List_Detail_Preview_Sections_Cancel_AndOverview()
    {
        var a = await _db.SeedTenantAsync();
        var b = await _db.SeedTenantAsync();
        var alice = Client(a.OrganizationId);
        var bob = Client(b.OrganizationId);

        // discovery
        var types = await PayloadAsync(await alice.GetAsync($"{Reports}/types"));
        types.GetArrayLength().Should().Be(9);
        (await PayloadAsync(await alice.GetAsync($"{Reports}/configuration"))).GetProperty("entitled").GetBoolean().Should().BeTrue();

        // validation: a section the type does not offer is a 422; an unknown audit is a 404; another tenant's audit is a 404 too
        var badSection = await alice.SendAsync(Post($"{Reports}/validate", Config(a, "TechnicalIssues", sections: new[] { "metadata" })));
        badSection.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await alice.SendAsync(Post($"{Reports}/validate", new { websiteId = a.WebsiteId, auditRunId = Guid.NewGuid(), name = "x", reportType = "FullOnPage", format = "Csv" })))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await bob.SendAsync(Post($"{Reports}/validate", Config(a)))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var valid = await alice.SendAsync(Post($"{Reports}/validate", Config(a)));
        valid.StatusCode.Should().Be(HttpStatusCode.OK);
        (await PayloadAsync(valid)).GetProperty("sections").GetArrayLength().Should().Be(7);

        // creation is idempotent and the other tenant cannot see the report
        var id = await CreateReportAsync(alice, a, "api-key-1");
        (await CreateReportAsync(alice, a, "api-key-1")).Should().Be(id);
        var detail = await alice.GetAsync($"{Reports}/{id}");
        detail.StatusCode.Should().Be(HttpStatusCode.OK);
        (await PayloadAsync(detail)).GetProperty("status").GetString().Should().Be("Queued");
        (await bob.GetAsync($"{Reports}/{id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await bob.GetAsync($"{Reports}/{id}/status")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await bob.SendAsync(Post($"{Reports}/{id}/cancel", new { }))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await PayloadAsync(await alice.GetAsync($"{Reports}/{id}/status"))).GetProperty("estimatedSeconds").GetInt32().Should().BePositive();

        // history: pagination, filter, sort allow-list, tenant scope
        await CreateReportAsync(alice, a, "api-key-2", name: "Second report");
        var page = await PayloadAsync(await alice.GetAsync($"{Reports}?page=1&pageSize=1&sortBy=name&sortDirection=asc"));
        page.GetProperty("items").GetArrayLength().Should().Be(1);
        page.GetProperty("totalCount").GetInt32().Should().Be(2);
        page.GetProperty("items")[0].GetProperty("name").GetString().Should().Be("API audit report");
        (await PayloadAsync(await alice.GetAsync($"{Reports}?status=Completed"))).GetProperty("totalCount").GetInt32().Should().Be(0);
        (await alice.GetAsync($"{Reports}?sortBy=password")).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await PayloadAsync(await bob.GetAsync(Reports))).GetProperty("totalCount").GetInt32().Should().Be(0);

        // preview and one section, built from the pinned audit (analyses that were not run are unavailable, never zero)
        var preview = await alice.GetAsync($"{Reports}/{id}/preview");
        preview.StatusCode.Should().Be(HttpStatusCode.OK, await preview.Content.ReadAsStringAsync());
        var previewData = await PayloadAsync(preview);
        previewData.GetProperty("sections").GetArrayLength().Should().Be(7);
        previewData.GetProperty("audit").GetProperty("auditRunId").GetGuid().Should().Be(a.SnapshotId);
        var summary = await PayloadAsync(await alice.GetAsync($"{Reports}/{id}/sections/summary"));
        summary.GetProperty("key").GetString().Should().Be("summary");
        summary.GetProperty("data").GetProperty("scoreMethod").GetString().Should().Be("weighted-severity-density-v1");
        (await alice.GetAsync($"{Reports}/{id}/sections/nonsense")).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        // cancel (idempotent), then the overview cards
        (await PayloadAsync(await alice.SendAsync(Post($"{Reports}/{id}/cancel", new { })))).GetProperty("status").GetString().Should().Be("Cancelled");
        (await alice.SendAsync(Post($"{Reports}/{id}/cancel", new { }))).StatusCode.Should().Be(HttpStatusCode.OK);
        var overview = await PayloadAsync(await alice.GetAsync($"{Reports}/overview?websiteId={a.WebsiteId}"));
        (overview.GetProperty("totalReports").GetInt32(), overview.GetProperty("cancelled").GetInt32(), overview.GetProperty("inProgress").GetInt32()).Should().Be((2, 1, 1));
        (await bob.GetAsync($"{Reports}/overview?websiteId={a.WebsiteId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // ---------------- exports ----------------

    [SqlServerFact]
    public async Task Exports_Request_Status_Process_Download_Archive_AndTenantIsolation()
    {
        var a = await _db.SeedTenantAsync();
        var b = await _db.SeedTenantAsync();
        var alice = Client(a.OrganizationId);
        var admin = Client(a.OrganizationId, "Admin");
        var bob = Client(b.OrganizationId);
        var reportId = await CreateReportAsync(alice, a, "export-report");

        // request: a CSV without a dataset is the detailed issue and page data; the same request returns the active export
        var requested = await alice.SendAsync(Post($"{Reports}/{reportId}/exports", new { format = "Csv" }, "export-key"));
        requested.StatusCode.Should().Be(HttpStatusCode.Accepted);
        requested.Headers.Location.Should().NotBeNull();
        var export = await PayloadAsync(requested);
        var exportId = export.GetProperty("id").GetGuid();
        export.GetProperty("dataset").GetString().Should().Be("IssuesAndPages");
        (await PayloadAsync(await alice.SendAsync(Post($"{Reports}/{reportId}/exports", new { format = "Csv" })))).GetProperty("id").GetGuid().Should().Be(exportId);
        (await alice.SendAsync(Post($"{Reports}/{reportId}/exports", new { format = "Xml" }))).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await bob.SendAsync(Post($"{Reports}/{reportId}/exports", new { format = "Csv" }))).StatusCode.Should().Be(HttpStatusCode.NotFound);

        // status and the lists (website filter, tenant scope)
        var status = await PayloadAsync(await alice.GetAsync($"{Exports}/{exportId}/status"));
        status.GetProperty("status").GetString().Should().Be("Queued");
        status.GetProperty("estimatedSeconds").GetInt32().Should().BePositive();
        (await PayloadAsync(await alice.GetAsync($"{Exports}?websiteId={a.WebsiteId}"))).GetProperty("totalCount").GetInt32().Should().Be(1);
        (await PayloadAsync(await alice.GetAsync($"{Exports}?websiteId={b.WebsiteId}"))).GetProperty("totalCount").GetInt32().Should().Be(0);
        (await PayloadAsync(await bob.GetAsync($"{Exports}/history"))).GetProperty("totalCount").GetInt32().Should().Be(0);
        (await alice.GetAsync($"{Exports}?status=Nonsense")).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await alice.GetAsync($"{Exports}/{exportId}/download")).StatusCode.Should().Be(HttpStatusCode.Conflict, "a queued export has no file yet");

        // the worker generates it (driven through the service so the test is deterministic)
        using (var scope = _factory.Value.Services.CreateScope())
        {
            var processed = await scope.ServiceProvider.GetRequiredService<IOnPageReportExportService>().ProcessPendingAsync(TimeSpan.FromMinutes(5), 10);
            processed.Should().BeGreaterThan(0);
        }
        var done = await PayloadAsync(await alice.GetAsync($"{Exports}/{exportId}"));
        done.GetProperty("status").GetString().Should().Be("Completed");
        done.GetProperty("downloadAvailable").GetBoolean().Should().BeTrue();
        done.GetProperty("sizeBytes").GetInt64().Should().BePositive();

        // download: owner gets a private attachment, another tenant gets a 404
        var download = await alice.GetAsync($"{Exports}/{exportId}/download");
        download.StatusCode.Should().Be(HttpStatusCode.OK);
        download.Content.Headers.ContentType!.MediaType.Should().Be("text/csv");
        download.Content.Headers.ContentDisposition!.DispositionType.Should().Be("attachment");
        download.Headers.CacheControl!.NoStore.Should().BeTrue();
        download.Headers.GetValues("X-Content-Type-Options").Should().Contain("nosniff");
        var bytes = await download.Content.ReadAsByteArrayAsync();
        bytes.Take(3).Should().Equal(new byte[] { 0xEF, 0xBB, 0xBF });
        Encoding.UTF8.GetString(bytes).Should().Contain("Dataset");
        (await bob.GetAsync($"{Exports}/{exportId}/download")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await bob.GetAsync($"{Exports}/{exportId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await bob.DeleteAsync($"{Exports}/{exportId}")).StatusCode.Should().Be(HttpStatusCode.Forbidden, "a Member cannot delete, whatever the tenant");
        (await _factory.Value.CreateClient().GetAsync($"{Exports}/{exportId}/download")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // the report's own file path uses the same checks (this report has not generated yet)
        (await alice.GetAsync($"{Reports}/{reportId}/download")).StatusCode.Should().Be(HttpStatusCode.Conflict);

        // an admin deletes it: the record is archived, the file is gone and the history still lists it
        var archived = await admin.DeleteAsync($"{Exports}/{exportId}");
        archived.StatusCode.Should().Be(HttpStatusCode.OK);
        (await PayloadAsync(archived)).GetProperty("status").GetString().Should().Be("Archived");
        (await admin.DeleteAsync($"{Exports}/{exportId}")).StatusCode.Should().Be(HttpStatusCode.OK, "deleting again is idempotent");
        (await alice.GetAsync($"{Exports}/{exportId}/download")).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await PayloadAsync(await alice.GetAsync($"{Exports}"))).GetProperty("totalCount").GetInt32().Should().Be(0, "archived exports are hidden from the queue list");
        (await PayloadAsync(await alice.GetAsync($"{Exports}/history?status=Archived"))).GetProperty("totalCount").GetInt32().Should().Be(1);
    }

    [BrowserFact]
    public async Task PdfExport_IsRenderedByTheRealBrowser_AndDownloadsAsAPrivatePdf()
    {
        var t = await _db.SeedTenantAsync();
        var client = Client(t.OrganizationId);
        var reportId = await CreateReportAsync(client, t, "pdf-report");

        var requested = await client.SendAsync(Post($"{Reports}/{reportId}/exports", new { format = "Pdf" }));
        requested.StatusCode.Should().Be(HttpStatusCode.Accepted, await requested.Content.ReadAsStringAsync());
        var exportId = (await PayloadAsync(requested)).GetProperty("id").GetGuid();
        (await PayloadAsync(requested)).GetProperty("dataset").GetString().Should().Be("ExecutiveSummary");

        using (var scope = _factory.Value.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<IOnPageReportExportService>().ProcessPendingAsync(TimeSpan.FromMinutes(5), 10);
        }
        var done = await PayloadAsync(await client.GetAsync($"{Exports}/{exportId}"));
        done.GetProperty("status").GetString().Should().Be("Completed", done.GetRawText());

        var download = await client.GetAsync($"{Exports}/{exportId}/download");
        download.StatusCode.Should().Be(HttpStatusCode.OK);
        download.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
        download.Headers.CacheControl!.NoStore.Should().BeTrue();
        var bytes = await download.Content.ReadAsByteArrayAsync();
        Encoding.ASCII.GetString(bytes, 0, 5).Should().Be("%PDF-");
        bytes.Length.Should().BeGreaterThan(2_000);
    }

    // ---------------- share ----------------

    [SqlServerFact]
    public async Task Share_OnlyCompletedReports_OnlyToMembers_NeverToOutsiders()
    {
        var t = await _db.SeedTenantAsync();
        var owner = Guid.NewGuid();
        var mate = Guid.NewGuid();
        await SeedMemberAsync(t.OrganizationId, owner, "owner-" + owner.ToString("N") + "@example.com", 2);
        await SeedMemberAsync(t.OrganizationId, mate, "mate-" + mate.ToString("N") + "@example.com", 0);
        var client = Client(t.OrganizationId, "Owner", owner);
        var reportId = await CreateReportAsync(client, t, "share-report");
        var teammate = "mate-" + mate.ToString("N") + "@example.com";

        (await client.SendAsync(Post($"{Reports}/{reportId}/share", new { recipients = new[] { teammate } }))).StatusCode.Should().Be(HttpStatusCode.Conflict, "the report is not completed yet");

        await _db.ExecuteAsync("UPDATE dbo.onpage_reports SET status = N'Completed' WHERE id = @id", ("@id", reportId));
        (await client.SendAsync(Post($"{Reports}/{reportId}/share", new { recipients = new[] { "stranger@elsewhere.com" } }))).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await client.SendAsync(Post($"{Reports}/{reportId}/share", new { recipients = new[] { "owner-" + owner.ToString("N") + "@example.com" } }))).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await client.SendAsync(Post($"{Reports}/{reportId}/share", new { recipients = Array.Empty<string>() }))).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var shared = await client.SendAsync(Post($"{Reports}/{reportId}/share", new { recipients = new[] { teammate }, message = "Please take a look" }));
        shared.StatusCode.Should().Be(HttpStatusCode.OK, await shared.Content.ReadAsStringAsync());
        var result = await PayloadAsync(shared);
        // the mail provider is disabled in this environment, so the delivery is recorded as failed (skipped), not lost
        (result.GetProperty("sent").GetInt32() + result.GetProperty("skipped").GetInt32()).Should().Be(1);
        (await _db.ScalarAsync<int>("SELECT COUNT(*) FROM dbo.report_deliveries WHERE organization_id = @o AND report_type = N'OnPageReportShared'", ("@o", t.OrganizationId))).Should().Be(1);

        var otherTenant = Client((await _db.SeedTenantAsync()).OrganizationId, "Owner");
        (await otherTenant.SendAsync(Post($"{Reports}/{reportId}/share", new { recipients = new[] { teammate } }))).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private Task SeedMemberAsync(Guid org, Guid user, string email, int role) =>
        _db.ExecuteAsync(
            """
            INSERT INTO dbo.users (id, email, normalized_email, password_hash, display_name) VALUES (@u, @e, UPPER(@e), N'x', @n);
            INSERT INTO dbo.organization_users (id, organization_id, user_id, role) VALUES (NEWID(), @o, @u, @r);
            """, ("@u", user), ("@e", email), ("@n", email.Split('@')[0]), ("@o", org), ("@r", role));
}
