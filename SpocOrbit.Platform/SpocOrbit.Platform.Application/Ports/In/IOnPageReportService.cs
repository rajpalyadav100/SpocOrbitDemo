using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>DG-ON-014 Flow 1: On-Page SEO report configuration, creation, status, preview, section data, history and background generation. Tenant scoped.</summary>
public interface IOnPageReportService
{
    /// <summary>Report types the organization may use (empty when the plan does not include reports).</summary>
    Task<IReadOnlyList<OnPageReportTypeDto>> ListTypesAsync(Guid organizationId, CancellationToken ct = default);

    Task<OnPageReportConfigurationDto> GetConfigurationAsync(Guid organizationId, CancellationToken ct = default);

    /// <summary>Validates website, audit run, sections, format and entitlement without creating anything. Throws ValidationException / NotFoundException / EntitlementException.</summary>
    Task<OnPageReportValidationDto> ValidateAsync(Guid organizationId, OnPageReportConfig config, CancellationToken ct = default);

    /// <summary>Validates and queues a report. A repeat of the same idempotency key by the same user returns the existing report and never meters twice.</summary>
    Task<OnPageReportDto> CreateAsync(Guid organizationId, Guid userId, OnPageReportConfig config, string? idempotencyKey, CancellationToken ct = default);

    /// <summary>Cancels a queued or running report (idempotent); the plan usage recorded at creation is reversed. A finished report cannot be cancelled.</summary>
    Task<OnPageReportDto> CancelAsync(Guid organizationId, Guid reportId, CancellationToken ct = default);

    /// <summary>Report Center cards: reports by state and export downloads for the scope and period.</summary>
    Task<OnPageReportOverviewDto> GetOverviewAsync(Guid organizationId, Guid? websiteId, DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct = default);

    Task<PagedResult<OnPageReportDto>> ListAsync(Guid organizationId, OnPageReportListFilter filter, CancellationToken ct = default);
    Task<OnPageReportDto> GetAsync(Guid organizationId, Guid reportId, CancellationToken ct = default);
    Task<OnPageReportStatusDto> GetStatusAsync(Guid organizationId, Guid reportId, CancellationToken ct = default);

    /// <summary>Report data for the selected sections, built from the pinned audit before any export.</summary>
    Task<OnPageReportDataDto> GetPreviewAsync(Guid organizationId, Guid reportId, CancellationToken ct = default);
    Task<OnPageReportSectionDto> GetSectionAsync(Guid organizationId, Guid reportId, string sectionKey, CancellationToken ct = default);

    /// <summary>Worker entry point: claims and generates due reports, fails exhausted ones and applies file retention. Returns the number of reports processed.</summary>
    Task<int> ProcessPendingAsync(TimeSpan lease, int batchSize, CancellationToken ct = default);
}
