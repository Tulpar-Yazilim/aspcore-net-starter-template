using System.Threading;
using System.Threading.Tasks;
using Business.Helpers;
using MediatR;

namespace Business.Handlers.Hub.Connect;

public class ConnectCommandRequest : IRequest
{
    public string Username { get; set; }
}

public class ConnectCommandHandler(ISignalRClientHelper signalRClientHelper) : IRequestHandler<ConnectCommandRequest>
{
    public Task Handle(ConnectCommandRequest request, CancellationToken cancellationToken) =>
        signalRClientHelper.SendToOthersAsync(request.Username, "user_online", new { username = request.Username });
}
