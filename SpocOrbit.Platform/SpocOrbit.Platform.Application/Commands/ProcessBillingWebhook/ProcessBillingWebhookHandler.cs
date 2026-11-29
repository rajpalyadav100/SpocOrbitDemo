using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Ports.In;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.ProcessBillingWebhook;

public class ProcessBillingWebhookHandler : IRequestHandler<ProcessBillingWebhookRequest, ApiResponse<WebhookResult>>
{
    private readonly IServiceContainer _serviceContainer;

    public ProcessBillingWebhookHandler(IServiceContainer serviceContainer) => _serviceContainer = serviceContainer;

    public async Task<ApiResponse<WebhookResult>> Handle(ProcessBillingWebhookRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.BillingService
            .ProcessWebhookAsync(request.Provider, request.Payload, request.Signature, request.EventId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<WebhookResult>.Ok(result);
    }
}
