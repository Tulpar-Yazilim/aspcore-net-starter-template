using System.Threading;
using System.Threading.Tasks;
using Business.Helpers;
using Core.Enums;
using Core.Extensions;
using Microsoft.EntityFrameworkCore;
using DataAccess;
using System.Linq;
using MediatR;

namespace Business.Handlers.Hub.Connect;

public class ConnectCommandRequest : IRequest
{
    public string Username { get; set; }
}

public class ConnectCommandHandler(
    AppDbContext db,
    ISignalRClientHelper signalRClientHelper)
    : IRequestHandler<ConnectCommandRequest>
{
    public async Task Handle(ConnectCommandRequest request, CancellationToken cancellationToken)
    {
        var username = request.Username;

        var usernames = await db.Accounts
            .Where(x => x.Username != username && x.AccountStatus == AccountStatus.Active)
            .Select(x => x.Username).ToListAsync(cancellationToken);

        foreach (var other in usernames)
        {
            await signalRClientHelper.SendToUserAsync(other, "user_online", new { username });
        }
    }
}