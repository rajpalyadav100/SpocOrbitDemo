using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Technical;

namespace SpocOrbit.Platform.Application.Commands.EvaluateTechnicalAudit;

/// <summary>DG-ON-004: evaluates the Technical SEO rules against the stored page facts of a completed audit (crawl job).
/// An empty <see cref="RuleCodes"/> list means every enabled rule.</summary>
public class EvaluateTechnicalAuditRequest : IRequest<ApiResponse<TechnicalEvaluationResultDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid CrawlJobId { get; set; }
    public List<string> RuleCodes { get; set; } = new();
    public bool ForceReevaluation { get; set; }
}
