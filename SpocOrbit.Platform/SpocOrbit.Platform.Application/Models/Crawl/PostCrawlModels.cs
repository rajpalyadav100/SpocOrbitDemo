namespace SpocOrbit.Platform.Application.Models.Crawl;

/// <summary>DG-ON-XXX: crawl_post_runs row. <c>Stage</c>: Analyses → WaitingForAnalyses → Done. <c>Status</c>: Pending, Running, Completed, CompletedWithErrors, Failed.</summary>
public sealed class PostCrawlRunRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid WebsiteId { get; set; }
    public Guid CrawlJobId { get; set; }
    public string ModulesJson { get; set; } = "[]";
    public string Stage { get; set; } = PostCrawlStages.Analyses;
    public string Status { get; set; } = PostCrawlStatuses.Pending;
    public string? ResultsJson { get; set; }
    public int AttemptCount { get; set; }
    public DateTimeOffset NextAttemptAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>GAP-08: when the run finished (null while it is still pending or running).</summary>
    public DateTimeOffset? CompletedAt { get; set; }
}

/// <summary>DG-ON-XXX: stages of a post-crawl run.</summary>
public static class PostCrawlStages
{
    public const string Analyses = "Analyses";
    public const string WaitingForAnalyses = "WaitingForAnalyses";
    public const string Done = "Done";
}

/// <summary>DG-ON-XXX: statuses of a post-crawl run.</summary>
public static class PostCrawlStatuses
{
    public const string Pending = "Pending";
    public const string Running = "Running";
    public const string Completed = "Completed";
    public const string CompletedWithErrors = "CompletedWithErrors";
    public const string Failed = "Failed";
}

/// <summary>
/// DG-ON-XXX: what happened when one module was started for a crawl. <c>Outcome</c>: Started (queued or evaluated), Skipped (the module
/// declined, e.g. no extracted page facts, plan limit or disabled in its settings; <c>Message</c> says why) or Failed (unexpected error).
/// </summary>
public sealed record PostCrawlModuleOutcome(string Module, string Outcome, string? Message)
{
    public const string Started = "Started";
    public const string Skipped = "Skipped";
    public const string Failed = "Failed";
}

/// <summary>DG-ON-XXX: the crawl a post-crawl module is started for.</summary>
public sealed record PostCrawlTarget(Guid OrganizationId, Guid WebsiteId, Guid CrawlJobId);

/// <summary>
/// GAP-08: what the API reports for one module of a crawl's post-crawl run. Done = its own run finished; Processing = started and still
/// running; Skipped = the module declined (the reason says why); Failed = it could not start or its own run failed; Pending = selected
/// but not started yet; NotSelected = not part of this crawl's selection.
/// </summary>
public static class PostCrawlModuleStatuses
{
    public const string Done = "Done";
    public const string Processing = "Processing";
    public const string Skipped = "Skipped";
    public const string Failed = "Failed";
    public const string Pending = "Pending";
    public const string NotSelected = "NotSelected";
}

/// <summary>GAP-08: one module's result for a crawl, in <c>PostCrawlModules.All</c> order. <c>FinishedAt</c> is null until it ends.</summary>
public sealed record CrawlPostRunModuleDto(string Module, string Status, string? Reason, DateTimeOffset? FinishedAt);

/// <summary>
/// GAP-08: the automatic post-crawl analyses of one crawl job. <c>RunStatus</c> is the run's status (Pending, Running, Completed,
/// CompletedWithErrors, Failed) or null when the crawl has no post-crawl run, in which case <c>Modules</c> is empty.
/// </summary>
public sealed record CrawlPostRunsDto(Guid CrawlJobId, string? RunStatus, DateTimeOffset? CompletedAt, IReadOnlyList<CrawlPostRunModuleDto> Modules);
