using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>
/// DG-ON-012 Flow 2: page-specific fix plans and their implementation checklist. Every call first proves the website belongs to the organization (404 otherwise); the page, baseline audit,
/// recommendations and plan are reached only through that website, and a recommendation from another page is rejected (404). Progress is derived from the checklist items. Nothing here
/// changes the live website: a plan is a tracking record and its guide is guidance only.
/// </summary>
public interface IPerformanceFixPlanService
{
    /// <summary>Creates a plan for one page with the selected recommendations as checklist items. The baseline audit defaults to the page's latest finished audit. 409 when the page has not been measured.</summary>
    Task<FixPlanDto> CreatePlanAsync(Guid organizationId, Guid userId, Guid websiteId, Guid pageId, FixPlanCreateInput input, CancellationToken ct = default);

    Task<PagedResult<FixPlanListItemDto>> ListPlansAsync(Guid organizationId, Guid websiteId, Guid? pageId, string? status, int page, int pageSize, CancellationToken ct = default);

    Task<FixPlanDto> GetPlanAsync(Guid organizationId, Guid websiteId, Guid planId, CancellationToken ct = default);

    /// <summary>Edits title, description, target score and status (history records every change). 409 for an archived plan or when completing a plan with open items.</summary>
    Task<FixPlanDto> UpdatePlanAsync(Guid organizationId, Guid userId, Guid websiteId, Guid planId, FixPlanUpdateInput input, CancellationToken ct = default);

    /// <summary>Adds a checklist item, from a recommendation of the plan's page or a manual item. 409 when the recommendation is already on the plan.</summary>
    Task<FixPlanItemDto> AddItemAsync(Guid organizationId, Guid userId, Guid websiteId, Guid planId, FixPlanItemInput input, CancellationToken ct = default);

    Task<FixPlanItemDto> UpdateItemAsync(Guid organizationId, Guid userId, Guid websiteId, Guid planId, Guid itemId, FixPlanItemUpdateInput input, CancellationToken ct = default);

    /// <summary>Changes an item's status (idempotent for the same status). Stamps started/completed dates and records the change in history.</summary>
    Task<FixPlanItemDto> UpdateItemStatusAsync(Guid organizationId, Guid userId, Guid websiteId, Guid planId, Guid itemId, FixPlanStatusInput input, CancellationToken ct = default);

    Task<FixPlanProgressDto> GetProgressAsync(Guid organizationId, Guid websiteId, Guid planId, CancellationToken ct = default);

    Task<PagedResult<FixPlanHistoryDto>> GetHistoryAsync(Guid organizationId, Guid websiteId, Guid planId, int page, int pageSize, CancellationToken ct = default);

    /// <summary>Technical implementation guide of an item from the recommendation catalog and any stored AI explanation. Never calls the AI provider and never charges credits.</summary>
    Task<FixItemGuideDto> GetItemGuideAsync(Guid organizationId, Guid websiteId, Guid planId, Guid itemId, CancellationToken ct = default);
}
