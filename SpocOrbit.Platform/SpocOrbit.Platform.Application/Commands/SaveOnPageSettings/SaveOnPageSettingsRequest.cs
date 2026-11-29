using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Crawl;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.SaveOnPageSettings;

/// <summary>
/// DG-ON-017: saves a website's On-Page SEO Settings. Each section is optional; an omitted section (or field) keeps its saved value.
/// <see cref="Modules"/> are backend registry codes (PostCrawlModules); [] turns every automatic analysis off.
/// </summary>
public class SaveOnPageSettingsRequest : IRequest<ApiResponse<OnPageSettingsDto>>
{
    public Guid WebsiteId { get; set; }
    public OnPageScheduleInput? Schedule { get; set; }
    public List<string>? Modules { get; set; }
    public CrawlScopeInput? Scope { get; set; }
    public CrawlExecutionInput? Execution { get; set; }
    public CrawlNotificationInput? Notifications { get; set; }
}
