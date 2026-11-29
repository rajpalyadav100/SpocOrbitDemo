using MediatR;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Seo.Recommendations;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ExportRecommendations;

public class ExportRecommendationsHandler : IRequestHandler<ExportRecommendationsRequest, RecommendationExportDto>
{
    private const int MaxRows = 5000;

    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ExportRecommendationsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<RecommendationExportDto> Handle(ExportRecommendationsRequest request, CancellationToken cancellationToken)
    {
        var filter = new RecommendationFilter(request.WebsiteId, request.AuditId, request.Search, request.Type, request.Priority, request.Status, request.Source, null, null, null,
            request.DateFrom, request.DateTo, null, true, request.Tag);
        var rows = await _serviceContainer.RecommendationService.ExportAsync(_currentUser.OrganizationId, filter, MaxRows, cancellationToken).ConfigureAwait(false);
        return new RecommendationExportDto("recommendations.csv", (stream, ct) => RecommendationCsv.WriteAsync(rows, stream, ct));
    }
}
