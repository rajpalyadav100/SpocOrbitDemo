using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Websites;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.IssueVerificationToken;

public class IssueVerificationTokenRequest : IRequest<ApiResponse<VerificationChallenge>>
{
    public Guid WebsiteId { get; set; }
}
