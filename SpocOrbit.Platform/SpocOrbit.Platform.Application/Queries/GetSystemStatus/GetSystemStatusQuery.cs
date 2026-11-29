using SpocOrbit.Platform.Application.Models.BaseResponse;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetSystemStatus;

/// <summary>FE-MNT-001: anonymous system status (maintenance window + server time) for the SPA's maintenance gate.</summary>
public sealed record GetSystemStatusQuery : IRequest<ApiResponse<SystemStatusDto>>;

/// <summary>Mirrors the SPA's <c>MaintenanceInfo</c> (types/system.ts).</summary>
public sealed record MaintenanceInfoDto(bool Active, DateTimeOffset? StartsAtUtc, DateTimeOffset? EndsAtUtc, string? TimeZone, string? Message);

public sealed record SystemStatusDto(MaintenanceInfoDto Maintenance, DateTimeOffset ServerTimeUtc);
