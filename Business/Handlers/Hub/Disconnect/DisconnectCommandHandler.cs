using System.Threading;
using System.Threading.Tasks;
using Business.Helpers;
using MediatR;

namespace Business.Handlers.Hub.Disconnect;

public class DisconnectCommandRequest : IRequest
{
    public string Username { get; set; }
}

public class DisconnectCommandHandler(ISignalRClientHelper signalRClientHelper) : IRequestHandler<DisconnectCommandRequest>
{
    public Task Handle(DisconnectCommandRequest request, CancellationToken cancellationToken) =>
        signalRClientHelper.SendToOthersAsync(request.Username, "user_offline", new { username = request.Username });
}
