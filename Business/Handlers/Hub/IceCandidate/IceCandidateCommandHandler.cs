using System.Threading;
using System.Threading.Tasks;
using Business.Helpers;
using Core.Extensions;
using System.Linq;
using Core.Security;
using MediatR;

namespace Business.Handlers.Hub.IceCandidate;

public class IceCandidateCommandRequest : IRequest
{
    public string TargetUsername { get; set; }
    public string Candidate { get; set; }
}

public class IceCandidateCommandHandler(
    ISignalRClientHelper signalRClientHelper,
    CurrentUser user)
    : IRequestHandler<IceCandidateCommandRequest>
{
    public async Task Handle(IceCandidateCommandRequest request, CancellationToken cancellationToken)
    {
        var currentUsername = user.Username;

        await signalRClientHelper.SendToUserAsync(request.TargetUsername, "ice_candidate",
            new { callerUsername = currentUsername, candidate = request.Candidate });

    }
}