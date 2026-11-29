using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Fixes;
using SpocOrbit.Platform.Application.Models.Organizations;
using SpocOrbit.Platform.Application.Models.Problems;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Entities.Identity;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Tests.TestSupport;

// In-memory fakes shared by the BE-FIX-001 tests (the repo uses no mocking library).

/// <summary>Returns one finding, but only to the organization that owns it (anyone else gets null, like the real SQL).</summary>
internal sealed class FakeFixProblems : IProblemRepository
{
    public ProblemDetailRow? Detail { get; set; }
    public Guid OwnerOrganizationId { get; set; }

    public Task<ProblemDetailRow?> GetDetailAsync(Guid organizationId, ProblemSource source, Guid findingId, CancellationToken ct = default) =>
        Task.FromResult(Detail is not null && organizationId == OwnerOrganizationId && findingId == Detail.Id ? Detail : null);

    public Task<(IReadOnlyList<ProblemRow> Items, long TotalCount)> ListAsync(Guid o, ProblemFilters f, PageRequest p, int countCap, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<ProblemSummaryRow> GetSummaryAsync(Guid o, Guid? w, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<ProblemOverviewRows> GetOverviewAsync(Guid o, ProblemFilters f, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<IReadOnlyList<ProblemHistoryRow>> GetHistoryAsync(Guid o, Guid w, ProblemSource s, string fingerprint, int take, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<IReadOnlyList<ProblemRuleCodeRow>> ListRuleCodesAsync(Guid o, CancellationToken ct = default) => throw new NotSupportedException();
}

internal sealed class FakeFixCenterRepo : IFixCenterRepository
{
    private long _version;

    public readonly List<FixRecommendationRow> Recommendations = new();
    public readonly List<ReviewMarkRow> Marks = new();
    public readonly List<NewFixAuditEvent> Audit = new();
    public int RecommendationsAdded { get; private set; }

    public Task<FixRecommendationRow?> GetByKeyAsync(Guid organizationId, Guid websiteId, string fingerprint, string templateKey,
        int templateVersion, string evidenceHash, CancellationToken ct = default) =>
        Task.FromResult(Recommendations.FirstOrDefault(r => r.WebsiteId == websiteId && r.Fingerprint == fingerprint
            && r.TemplateKey == templateKey && r.TemplateVersion == templateVersion && r.EvidenceHash == evidenceHash));

    public Task<FixRecommendationRow> AddRecommendationAsync(Guid organizationId, NewFixRecommendation r, CancellationToken ct = default)
    {
        var row = new FixRecommendationRow
        {
            Id = Guid.NewGuid(), WebsiteId = r.WebsiteId, Source = r.Source, FindingId = r.FindingId, RuleCode = r.RuleCode,
            FixKind = r.LegacyFixKind, Confidence = r.LegacyConfidence, RequiresManualReview = r.RequiresManualReview,
            Guidance = r.Guidance, CodeBefore = r.CodeBefore, CodeAfter = r.CodeAfter, GeneratedBy = "system",
            GeneratedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow, Fingerprint = r.Fingerprint, Category = r.Category,
            TemplateKey = r.TemplateKey, TemplateVersion = r.TemplateVersion, EvidenceHash = r.EvidenceHash, FixType = r.FixType,
            ConfidenceScore = r.ConfidenceScore, ConfidenceBand = r.ConfidenceBand, ConfidenceFactors = r.ConfidenceFactorsJson,
            ReviewRequirement = r.ReviewRequirement, ReviewReasons = r.ReviewReasonsJson, Impact = r.Impact, Steps = r.StepsJson,
            CodeExamples = r.CodeExamplesJson, BeforeAfterMetadata = r.BeforeAfterMetadataJson, ReferencesJson = r.ReferencesJson,
            OtherElements = r.OtherElementsJson
        };
        Recommendations.Add(row);
        RecommendationsAdded++;
        return Task.FromResult(row);
    }

    public Task<ReviewMarkRow?> GetActiveMarkAsync(Guid organizationId, Guid websiteId, string fingerprint, CancellationToken ct = default) =>
        Task.FromResult(Marks.FirstOrDefault(m => m.OrganizationId == organizationId && m.WebsiteId == websiteId
            && m.Fingerprint == fingerprint && m.State == "MarkedForReview"));

    public Task<ReviewMarkRow?> GetMarkByIdAsync(Guid organizationId, Guid markId, CancellationToken ct = default) =>
        Task.FromResult(Marks.FirstOrDefault(m => m.OrganizationId == organizationId && m.Id == markId));

    public Task<ReviewMarkRow> AddMarkAsync(Guid organizationId, Guid websiteId, string fingerprint, string ruleCode, string? note,
        Guid? assigneeUserId, Guid markedByUserId, CancellationToken ct = default)
    {
        var mark = new ReviewMarkRow
        {
            Id = Guid.NewGuid(), OrganizationId = organizationId, WebsiteId = websiteId, Fingerprint = fingerprint, RuleCode = ruleCode,
            State = "MarkedForReview", Note = note, AssigneeUserId = assigneeUserId, MarkedByUserId = markedByUserId,
            MarkedByName = "Marker", MarkedAt = DateTimeOffset.UtcNow, RowVersion = NextVersion()
        };
        Marks.Add(mark);
        return Task.FromResult(mark);
    }

    public Task<int> UpdateMarkAsync(Guid organizationId, Guid markId, byte[] expectedVersion, string? note, Guid? assigneeUserId,
        CancellationToken ct = default)
    {
        var mark = Marks.FirstOrDefault(m => m.Id == markId && m.State == "MarkedForReview");
        if (mark is null || !mark.RowVersion.SequenceEqual(expectedVersion)) return Task.FromResult(0);

        mark.Note = note;
        mark.AssigneeUserId = assigneeUserId;
        mark.RowVersion = NextVersion();
        return Task.FromResult(1);
    }

    public Task<int> ClearMarkAsync(Guid organizationId, Guid markId, byte[] expectedVersion, Guid clearedByUserId, CancellationToken ct = default)
    {
        var mark = Marks.FirstOrDefault(m => m.Id == markId && m.State == "MarkedForReview");
        if (mark is null || !mark.RowVersion.SequenceEqual(expectedVersion)) return Task.FromResult(0);

        mark.State = "Cleared";
        mark.ClearedByUserId = clearedByUserId;
        mark.RowVersion = NextVersion();
        return Task.FromResult(1);
    }

    public Task<bool> AddAuditEventAsync(NewFixAuditEvent auditEvent, CancellationToken ct = default)
    {
        if (auditEvent.DedupeKey is not null && Audit.Any(a => a.DedupeKey == auditEvent.DedupeKey)) return Task.FromResult(false);
        Audit.Add(auditEvent);
        return Task.FromResult(true);
    }

    public Task<(IReadOnlyList<FixAuditEventRow> Items, long TotalCount)> ListAuditEventsAsync(Guid organizationId, Guid websiteId,
        string fingerprint, PageRequest page, CancellationToken ct = default)
    {
        var rows = Audit.Where(a => a.OrganizationId == organizationId && a.WebsiteId == websiteId && a.Fingerprint == fingerprint)
            .Select(a => new FixAuditEventRow { Id = Guid.NewGuid(), Action = a.Action, ActorUserId = a.ActorUserId, Details = a.DetailsJson, OccurredAt = DateTimeOffset.UtcNow })
            .ToList();
        return Task.FromResult(((IReadOnlyList<FixAuditEventRow>)rows, (long)rows.Count));
    }

    public Task<(IReadOnlyList<ReviewMarkListRow> Items, long TotalCount)> ListMarksAsync(Guid organizationId, Guid? websiteId,
        Guid? assigneeUserId, string? state, PageRequest page, CancellationToken ct = default) => throw new NotSupportedException();

    public Task<IReadOnlyList<FixGroupRow>> ListGroupsAsync(Guid organizationId, Guid? websiteId, CancellationToken ct = default) =>
        throw new NotSupportedException();

    public Task<(IReadOnlyList<FixGroupProblemRow> Items, long TotalCount)> ListGroupProblemsAsync(Guid organizationId, string ruleCode,
        Guid? websiteId, PageRequest page, CancellationToken ct = default) => throw new NotSupportedException();

    public Task<FixMarkCountsRow> GetMarkCountsAsync(Guid organizationId, Guid? websiteId, Guid userId, CancellationToken ct = default) =>
        throw new NotSupportedException();

    private byte[] NextVersion() => BitConverter.GetBytes(++_version);
}

/// <summary>Looks recommendations up in the same in-memory store the center repository writes to.</summary>
internal sealed class FakeFixRepo : IFixRepository
{
    private readonly FakeFixCenterRepo _center;
    public FakeFixRepo(FakeFixCenterRepo center) => _center = center;

    public Task<FixRecommendationRow?> GetAsync(Guid organizationId, Guid websiteId, string source, Guid findingId, CancellationToken ct = default) =>
        Task.FromResult(_center.Recommendations.LastOrDefault(r => r.WebsiteId == websiteId && r.FindingId == findingId));

    public Task<FixRecommendationRow?> GetByIdAsync(Guid organizationId, Guid fixId, CancellationToken ct = default) =>
        Task.FromResult(_center.Recommendations.FirstOrDefault(r => r.Id == fixId));

    public Task<FixRecommendationRow?> UpdateStatusAsync(Guid organizationId, Guid fixId, FixReviewStatus status, CancellationToken ct = default) =>
        throw new NotSupportedException();

    public Task RecordAuditAsync(Guid organizationId, Guid? userId, Guid fixId, FixAuditAction action, string? metadata, CancellationToken ct = default) =>
        Task.CompletedTask;
}

internal sealed class FakeOrganizationRepo : IOrganizationRepository
{
    public Dictionary<Guid, int> Roles { get; } = new();
    public List<MemberRow> Members { get; } = new();

    public Task<int?> GetMemberRoleAsync(Guid organizationId, Guid userId, CancellationToken ct = default) =>
        Task.FromResult(Roles.TryGetValue(userId, out var role) ? (int?)role : null);

    public Task<IReadOnlyList<MemberRow>> GetMembersAsync(Guid organizationId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<MemberRow>>(Members);

    public Task AddAsync(Organization organization, CancellationToken ct = default) => throw new NotSupportedException();
    public Task AddMemberAsync(OrganizationUser membership, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<Organization?> GetByIdAsync(Guid id, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<IReadOnlyList<OrganizationListRow>> ListForUserAsync(Guid userId, CancellationToken ct = default) => throw new NotSupportedException();
    public Task UpdateMemberRoleAsync(Guid organizationId, Guid userId, int role, CancellationToken ct = default) => throw new NotSupportedException();
    public Task RemoveMemberAsync(Guid organizationId, Guid userId, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<int> CountByRoleAsync(Guid organizationId, int role, CancellationToken ct = default) => throw new NotSupportedException();
}
