using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Billing;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.PreviewUpgrade;

/// <summary>BE-FIX-BILL-001: read-only preview of an upgrade (price from the provider, limits that change). Sent as POST because it carries a body; it changes nothing.</summary>
public class PreviewUpgradeRequest : IRequest<ApiResponse<UpgradePreviewResponse>>
{
    public string PlanCode { get; set; } = string.Empty;
    public string? Interval { get; set; }
}
