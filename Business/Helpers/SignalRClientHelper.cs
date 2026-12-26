using System;
using System.Threading.Tasks;
using Business.Hub;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace Business.Helpers;

public interface ISignalRClientHelper
{
    Task SendToAllAsync(string method, object message);
    /// <summary>Everyone connected except this user.</summary>
    Task SendToOthersAsync(string username, string method, object message);

    /// <summary>Every device of the user.</summary>
    Task SendToUserAsync(string username, string method, object message);
    Task SendToGroupAsync(string groupName, string method, object message);
    Task AddToGroupAsync(string connectionId, string groupName);
    Task RemoveFromGroupAsync(string connectionId, string groupName);
}

public class SignalRClientHelper(
    IHubContext<TulparHub> hubContext,
    HubConnections connections,
    ILogger<SignalRClientHelper> logger)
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

    public async Task SendToOthersAsync(string username, string method, object message)
    {
        try
        {
            await hubContext.Clients.AllExcept(connections.IdsOf(username)).SendAsync(method, message);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "An error occurred while sending message to all except {Username} using method {Method}", username, method);
        }
    }

    public async Task SendToUserAsync(string username, string method, object message)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(username))
                return;

            await hubContext.Clients.User(username).SendAsync(method, message);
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