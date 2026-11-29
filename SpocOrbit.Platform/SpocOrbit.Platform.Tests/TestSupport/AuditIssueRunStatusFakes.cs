using SpocOrbit.Platform.Application.Ports.Out;

namespace SpocOrbit.Platform.Tests.TestSupport;

/// <summary>GAP-10 in-memory per-audit issue status store: one status per organization, audit, module and rule (like the unique index), scoped by website.</summary>
internal sealed class FakeAuditIssueRunStatusRepo : IAuditIssueRunStatusRepository
{
    public readonly Dictionary<(Guid Org, Guid Site, Guid Audit, string Module, string Rule), string> Rows = new();

    public Task<int> UpsertAsync(Guid organizationId, Guid websiteId, Guid auditId, string module, string ruleCode, string status, CancellationToken ct = default)
    {
        Rows[(organizationId, websiteId, auditId, module, ruleCode)] = status;
        return Task.FromResult(1);
    }

    public Task<int> DeleteAsync(Guid organizationId, Guid websiteId, Guid auditId, string module, string ruleCode, CancellationToken ct = default) =>
        Task.FromResult(Rows.Remove((organizationId, websiteId, auditId, module, ruleCode)) ? 1 : 0);

    public Task<IReadOnlyList<AuditIssueRunStatusRow>> ListForAuditsAsync(Guid organizationId, Guid websiteId, string module, IReadOnlyCollection<Guid> auditIds,
        CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<AuditIssueRunStatusRow>>(Rows
            .Where(r => r.Key.Org == organizationId && r.Key.Site == websiteId && r.Key.Module == module && auditIds.Contains(r.Key.Audit))
            .Select(r => new AuditIssueRunStatusRow { AuditId = r.Key.Audit, RuleCode = r.Key.Rule, Status = r.Value }).ToList());
}
