using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.Ping;

public sealed class PingQueryHandler : IRequestHandler<PingQuery, ApiResponse<PingResponse>>
{
    private readonly IClock _clock;

    public PingQueryHandler(IClock clock) => _clock = clock;

    public Task<ApiResponse<PingResponse>> Handle(PingQuery request, CancellationToken cancellationToken)
    {
        var who = string.IsNullOrWhiteSpace(request.Name) ? "world" : request.Name!.Trim();
        var response = new PingResponse($"Hello, {who}! SpocOrbit Platform API is running.", _clock.UtcNow);
        return Task.FromResult(ApiResponse<PingResponse>.Ok(response));
    }
}
