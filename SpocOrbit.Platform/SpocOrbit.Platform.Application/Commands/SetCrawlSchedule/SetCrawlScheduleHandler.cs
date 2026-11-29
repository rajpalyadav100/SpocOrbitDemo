using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.SetCrawlSchedule;

/// <summary>
/// DG-CRAWL-002, GAP-09: handles the deprecated <c>PUT crawl/schedule</c>. The schedule is written through the single schedule writer
/// (<see cref="IOnPageSettingsService.SaveLegacyFrequencyAsync"/>) and returned in the unchanged legacy shape.
/// </summary>
public class SetCrawlScheduleHandler : IRequestHandler<SetCrawlScheduleRequest, ApiResponse<CrawlScheduleDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public SetCrawlScheduleHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<CrawlScheduleDto>> Handle(SetCrawlScheduleRequest request, CancellationToken cancellationToken)
    {
        var schedule = await _serviceContainer.OnPageSettingsService
            .SaveLegacyFrequencyAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.Frequency, cancellationToken)
            .ConfigureAwait(false);

        // Legacy contract: a disabled schedule is reported as Manual.
        var dto = new CrawlScheduleDto(schedule.Enabled ? schedule.Frequency : "Manual", schedule.Enabled, schedule.NextRunAt, schedule.LastRunAt);
        return ApiResponse<CrawlScheduleDto>.Ok(dto, "Schedule updated.");
    }
}
