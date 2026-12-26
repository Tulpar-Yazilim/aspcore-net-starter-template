using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Core.Utilities.Security.Jwt;
using Microsoft.AspNetCore.SignalR;

namespace Business.Hub;

/// <summary>
/// The open connections of this instance. A user has one per device.
/// ponytail: with several instances, going online or offline is judged per instance; use shared storage if that matters.
/// </summary>
public class HubConnections
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, HubCallerContext> _connections = [];

    /// <summary>True if this is the user's first connection.</summary>
    public bool Add(HubCallerContext connection)
    {
        lock (_lock)
        {
            _connections[connection.ConnectionId] = connection;
            return Count(connection) == 1;
        }
    }

    /// <summary>True if this was the user's last connection.</summary>
    public bool Remove(HubCallerContext connection)
    {
        lock (_lock)
            return _connections.Remove(connection.ConnectionId) && Count(connection) == 0;
    }

    public List<string> IdsOf(string username)
    {
        lock (_lock)
            return _connections.Values.Where(x => x.UserIdentifier == username).Select(x => x.ConnectionId).ToList();
    }

    public List<HubCallerContext> All()
    {
        lock (_lock) return _connections.Values.ToList();
    }

    private int Count(HubCallerContext connection) =>
        _connections.Values.Count(x => x.UserIdentifier == connection.UserIdentifier);
}

/// <summary>Lets Clients.User(username) reach every device of a user.</summary>
public class UsernameProvider : IUserIdProvider
{
    public string GetUserId(HubConnectionContext connection) => connection.User?.FindFirst(TokenClaims.Username)?.Value;
}
