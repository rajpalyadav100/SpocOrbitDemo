using SpocOrbit.Platform.Application.Models.BaseResponse;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.Ping;

/// <summary>Foundation smoke-test query proving the MediatR + validation + logging pipeline works.</summary>
public sealed record PingQuery(string? Name) : IRequest<ApiResponse<PingResponse>>;

public sealed record PingResponse(string Message, DateTimeOffset ServerTimeUtc);
