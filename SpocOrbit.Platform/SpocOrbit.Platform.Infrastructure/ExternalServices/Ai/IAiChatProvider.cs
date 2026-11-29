using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Ports.Out;

namespace SpocOrbit.Platform.Infrastructure.ExternalServices.Ai;

/// <summary>
/// DG-AI-001: one wire protocol (<see cref="AiProviderKind"/>). Implementations return every provider failure as an <see cref="AiFailure"/> and let only
/// <see cref="OperationCanceledException"/> escape, so the router can tell a caller cancel from its own timeout. They never log prompts or response bodies.
/// </summary>
public interface IAiChatProvider
{
    AiProviderKind Kind { get; }

    Task<RecommendationAiResponse> SendAsync(AiTarget target, RecommendationAiRequest request, double temperature, CancellationToken ct);
}
