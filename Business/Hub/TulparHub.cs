using System;
using System.Threading.Tasks; 
using Business.Handlers.Hub.Connect;
using Business.Handlers.Hub.Disconnect; 
using Business.Helpers;
using Core.Utilities.Security.Jwt;
using MediatR;
using Microsoft.AspNetCore.Authorization;

namespace Business.Hub;

[Authorize]
public class TulparHub(IMediator mediator) : Microsoft.AspNetCore.SignalR.Hub
{
    private string Username => Context.User?.FindFirst(TokenClaims.Username)?.Value;

    public override async Task OnConnectedAsync()
    {
        if (!string.IsNullOrWhiteSpace(Username))
            AccountConnectionHelper.AddAccount(Context.ConnectionId, Username);

        await mediator.Send(new ConnectCommandRequest { Username = Username });
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception exception)
    {
        await mediator.Send(new DisconnectCommandRequest { Username = Username });
        AccountConnectionHelper.RemoveAccount(Context.ConnectionId);
        await base.OnDisconnectedAsync(exception);
    }
}