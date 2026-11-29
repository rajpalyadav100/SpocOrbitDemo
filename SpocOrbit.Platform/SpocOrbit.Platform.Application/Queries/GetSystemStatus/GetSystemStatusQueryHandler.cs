using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;
using Microsoft.Extensions.Options;

namespace SpocOrbit.Platform.Application.Queries.GetSystemStatus;

public sealed class GetSystemStatusQueryHandler : IRequestHandler<GetSystemStatusQuery, ApiResponse<SystemStatusDto>>
{
    private readonly IOptionsMonitor<MaintenanceOptions> _options;
    private readonly IClock _clock;

    public GetSystemStatusQueryHandler(IOptionsMonitor<MaintenanceOptions> options, IClock clock)
    {
        _options = options;
        _clock = clock;
    }

    public Task<ApiResponse<SystemStatusDto>> Handle(GetSystemStatusQuery request, CancellationToken cancellationToken)
    {
        var o = _options.CurrentValue;
        var now = _clock.UtcNow;
        // Enabled is the switch; a configured end time that has passed also counts as over, so a forgotten flag never
        // keeps the site in maintenance. A start time in the future means it is announced but not active yet.
        var active = o.Enabled
            && (o.StartsAtUtc is not { } start || start <= now)
            && (o.EndsAtUtc is not { } end || end > now);

        var maintenance = new MaintenanceInfoDto(active, o.StartsAtUtc, o.EndsAtUtc, o.TimeZone, o.Message);
        return Task.FromResult(ApiResponse<SystemStatusDto>.Ok(new SystemStatusDto(maintenance, now)));
    }
}
