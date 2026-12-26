using System;
using System.Threading.Tasks;
using Business.Hub;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace Business.Helpers;

public interface ISignalRClientHelper
{
    Task SendToAllAsync(string method, object message);
    Task SendToUserAsync(string username, string method, object message);
    Task SendToGroupAsync(string groupName, string method, object message);
    Task AddToGroupAsync(string connectionId, string groupName);
    Task RemoveFromGroupAsync(string connectionId, string groupName);
}

public class SignalRClientHelper(IHubContext<TulparHub> hubContext, ILogger<SignalRClientHelper> logger)
    : ISignalRClientHelper
{
    public async Task SendToAllAsync(string method, object message)
    {
        try
        {
            await hubContext.Clients.All.SendAsync(method, message);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "An error occurred while sending message to all clients using method {Method}", method);
        }
    }

    public async Task SendToUserAsync(string username, string method, object message)
    {
        try
        {
            
            if (string.IsNullOrWhiteSpace(username))
                return;

            var user = AccountConnectionHelper.GetAccountByUsername(username); 
            if (user == null)
                return;

            if (string.IsNullOrWhiteSpace(user.ConnectionId))
                return;

            await hubContext.Clients.Client(user.ConnectionId).SendAsync(method, message);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "An error occurred while sending message to user {Username} using method {Method}", username, method);
        }
    }

    public async Task SendToGroupAsync(string groupName, string method, object message)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(groupName))
                return;

            await hubContext.Clients.Group(groupName).SendAsync(method, message);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "An error occurred while sending message to group {GroupName} using method {Method}", groupName, method);
        }
    }

    public async Task AddToGroupAsync(string connectionId, string groupName)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(connectionId) || string.IsNullOrWhiteSpace(groupName))
                return;

            await hubContext.Groups.AddToGroupAsync(connectionId, groupName); 
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "An error occurred while adding connection {ConnectionId} to group {GroupName}", connectionId, groupName);
        }
    }

    public async Task RemoveFromGroupAsync(string connectionId, string groupName)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(connectionId) || string.IsNullOrWhiteSpace(groupName))
                return;

            await hubContext.Groups.RemoveFromGroupAsync(connectionId, groupName); 
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "An error occurred while removing connection {ConnectionId} from group {GroupName}", connectionId, groupName);
        }
    }
}