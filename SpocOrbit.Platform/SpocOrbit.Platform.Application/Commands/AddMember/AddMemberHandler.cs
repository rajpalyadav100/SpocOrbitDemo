using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Organizations;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Exceptions;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.AddMember;

public class AddMemberHandler : IRequestHandler<AddMemberRequest, ApiResponse<MemberSummary>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public AddMemberHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<MemberSummary>> Handle(AddMemberRequest request, CancellationToken cancellationToken)
    {
        if (request.OrganizationId != _currentUser.OrganizationId)
        {
            throw new ForbiddenException("Switch to this workspace before managing it.");
        }

        // DG-BILL-002: enforce the plan's team-member entitlement server-side (before creating).
        await _serviceContainer.EntitlementService
            .EnsureWithinLimitAsync(request.OrganizationId, "max_team_members", 1, cancellationToken).ConfigureAwait(false);

        // Fully-qualified: the Models DTO shares its name with this command's request type.
        var dto = new Models.Organizations.AddMemberRequest(request.Email, request.Role);
        var member = await _serviceContainer.OrganizationService
            .AddMemberAsync(request.OrganizationId, _currentUser.UserId, dto, cancellationToken).ConfigureAwait(false);

        await _serviceContainer.EntitlementService
            .RecordUsageAsync(request.OrganizationId, "max_team_members", 1, _currentUser.UserId, "member added", cancellationToken).ConfigureAwait(false);

        return ApiResponse<MemberSummary>.Ok(member, "Member added.");
    }
}
