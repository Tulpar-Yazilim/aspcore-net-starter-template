using System;
using System.Threading.Tasks;
using Business.Handlers.Hub.Connect;
using Business.Handlers.Hub.Disconnect;
using MediatR;
using Microsoft.AspNetCore.Authorization;

namespace Business.Hub;

[Authorize]
public class TulparHub(IMediator mediator, HubConnections connections) : Microsoft.AspNetCore.SignalR.Hub
{
    public override async Task OnConnectedAsync()
    {
        if (connections.Add(Context))
            await mediator.Send(new ConnectCommandRequest { Username = Context.UserIdentifier });
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception exception)
    {
        if (connections.Remove(Context))
            await mediator.Send(new DisconnectCommandRequest { Username = Context.UserIdentifier });
        await base.OnDisconnectedAsync(exception);
    }
}
