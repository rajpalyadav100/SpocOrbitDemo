using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Tests.TestSupport;

/// <summary>
/// GAP-18: in-memory unified issue status for the module service tests. Records each call, mirrors the finding status into the module's fake findings
/// through a mirror callback and stores the rule's status in a shared map (read back by the module fake's rule status rows).
/// The workflow rules themselves are covered by <c>AuditHistoryServiceTests</c>.
/// </summary>
internal sealed class FakeIssueStatusService : IIssueStatusService
{
    private readonly Dictionary<string, string> _reviewStatuses;
    private readonly Func<string, int, int> _mirror;

    /// <param name="reviewStatuses">Rule code to unified status, shared with the module fake repository.</param>
    /// <param name="mirror">Applies the finding status to the module fake's findings of a rule and returns the open or ignored findings it matched.</param>
    public FakeIssueStatusService(Dictionary<string, string> reviewStatuses, Func<string, int, int> mirror)
    {
        _reviewStatuses = reviewStatuses;
        _mirror = mirror;
    }

    public List<(Guid Org, Guid User, Guid Website, IssueStatusTarget Target, string Status)> Calls { get; } = new();

    public Task<IssueStatusChangeDto> SetIssueStatusAsync(Guid organizationId, Guid userId, Guid websiteId, IssueStatusTarget target, string status,
        CancellationToken ct = default)
    {
        var name = IssueStatuses.Normalize(status)
                   ?? throw new ValidationException(new Dictionary<string, string[]> { ["status"] = new[] { IssueStatuses.SettableMessage } });
        Calls.Add((organizationId, userId, websiteId, target, name));
        var rule = target.RuleCode ?? string.Empty;
        var findings = _mirror(rule, IssueStatuses.ToFindingStatus(name));
        _reviewStatuses[rule] = name;
        return Task.FromResult(new IssueStatusChangeDto(name, findings, 1));
    }
}
