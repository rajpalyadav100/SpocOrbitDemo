using FluentAssertions;
using SpocOrbit.Platform.Application.Models.AuditNotifications;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Constants;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>GAP-08: per-module status, reason and finish time of a crawl's post-crawl run (pure mapping, no I/O).</summary>
public sealed class PostCrawlOutcomesTests
{
    private static readonly DateTimeOffset RunDone = new(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset MetadataDone = new(2026, 11, 26, 9, 50, 0, TimeSpan.Zero);

    [Fact]
    public void BuildModules_MapsEveryModuleInRunOrder_WithStatusReasonAndFinishTime()
    {
        var run = new PostCrawlRunRow
        {
            ModulesJson = """["TechnicalSeo","Metadata","ContentQuality","LinksImages","Sitemaps","Recommendations"]""",
            ResultsJson = """
                [{"module":"TechnicalSeo","outcome":"Started","message":null},
                 {"module":"Metadata","outcome":"Started","message":null},
                 {"module":"ContentQuality","outcome":"Skipped","message":"No pages changed since the previous crawl."},
                 {"module":"LinksImages","outcome":"Failed","message":"The analysis could not be started."}]
                """,
            Status = PostCrawlStatuses.Running,
            CompletedAt = RunDone
        };
        var moduleRuns = new[]
        {
            new CrawlModuleResultRow { Module = PostCrawlModules.TechnicalSeo, Status = "Running" },
            new CrawlModuleResultRow { Module = PostCrawlModules.Metadata, Status = "Completed", CompletedAt = MetadataDone }
        };

        var modules = PostCrawlOutcomes.BuildModules(run, moduleRuns);

        modules.Select(m => m.Module).Should().Equal(PostCrawlModules.All);
        modules.Should().Equal(
            new CrawlPostRunModuleDto(PostCrawlModules.TechnicalSeo, PostCrawlModuleStatuses.Processing, null, null),
            new CrawlPostRunModuleDto(PostCrawlModules.Metadata, PostCrawlModuleStatuses.Done, null, MetadataDone),
            new CrawlPostRunModuleDto(PostCrawlModules.ContentQuality, PostCrawlModuleStatuses.Skipped, "No pages changed since the previous crawl.", RunDone),
            new CrawlPostRunModuleDto(PostCrawlModules.LinksImages, PostCrawlModuleStatuses.Failed, "The analysis could not be started.", RunDone),
            new CrawlPostRunModuleDto(PostCrawlModules.Sitemaps, PostCrawlModuleStatuses.Pending, null, null),
            new CrawlPostRunModuleDto(PostCrawlModules.StructuredData, PostCrawlModuleStatuses.NotSelected, null, null),
            new CrawlPostRunModuleDto(PostCrawlModules.PagePerformance, PostCrawlModuleStatuses.NotSelected, null, null),
            new CrawlPostRunModuleDto(PostCrawlModules.Recommendations, PostCrawlModuleStatuses.Pending, null, null));
    }

    [Fact]
    public void FinishedModules_OnlyModulesWhoseOwnRunCompleted()
    {
        // GAP-38: Failed, Skipped, still running (Processing), Pending and NotSelected modules have not finished.
        var run = new PostCrawlRunRow
        {
            ModulesJson = """["TechnicalSeo","Metadata","ContentQuality","LinksImages","Sitemaps"]""",
            ResultsJson = """
                [{"module":"TechnicalSeo","outcome":"Started","message":null},
                 {"module":"Metadata","outcome":"Failed","message":"boom"},
                 {"module":"ContentQuality","outcome":"Started","message":null},
                 {"module":"LinksImages","outcome":"Skipped","message":"No page facts."}]
                """
        };
        var moduleRuns = new[]
        {
            new CrawlModuleResultRow { Module = PostCrawlModules.TechnicalSeo, Status = "Completed" },
            new CrawlModuleResultRow { Module = PostCrawlModules.ContentQuality, Status = "Running" }
        };

        PostCrawlOutcomes.FinishedModules(run, moduleRuns).Should().BeEquivalentTo(new[] { PostCrawlModules.TechnicalSeo });
    }

    [Fact]
    public void BuildModules_NoPostCrawlRun_ReturnsEmpty()
    {
        PostCrawlOutcomes.BuildModules(null, null).Should().BeEmpty();
    }
}
