using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Crawling;

/// <summary>DG-ON-002: backend-owned progress calculation so the frontend never derives it from its own assumptions (pure).</summary>
public static class CrawlProgress
{
    /// <summary>
    /// Percent of discovered URLs that reached a terminal outcome: (crawled + skipped + failed) / discovered. A Completed job is always
    /// 100, a Pending job 0, and a Running job never reports 100 until it actually completes.
    /// </summary>
    public static int Percent(CrawlJobStatus status, int discovered, int crawled, int skipped, int failed, int skippedByLimit = 0)
    {
        if (status == CrawlJobStatus.Completed)
        {
            return 100;
        }
        if (status == CrawlJobStatus.Pending || discovered <= 0)
        {
            return 0;
        }

        // DG-CRAWL-XXX: URLs not fetched because the plan allowance was used up are a terminal outcome too.
        var processed = Math.Max(0, crawled) + Math.Max(0, skipped) + Math.Max(0, failed) + Math.Max(0, skippedByLimit);
        var percent = (int)Math.Floor(processed * 100d / discovered);
        return status == CrawlJobStatus.Running ? Math.Min(percent, 99) : Math.Min(percent, 100);
    }
}
