using System.Threading;
using System.Threading.Tasks;
using Business.Helpers;
using Core.Enums;
using Core.Extensions;
using Microsoft.EntityFrameworkCore;
using DataAccess;
using System.Linq;
using MediatR;

namespace Business.Handlers.Hub.Disconnect;

public class DisconnectCommandRequest : IRequest
{
    public string Username { get; set; }
}

public class DisconnectCommandHandler(
    AppDbContext db,
    ISignalRClientHelper signalRClientHelper)
    : IRequestHandler<DisconnectCommandRequest>
{
    public async Task Handle(DisconnectCommandRequest request, CancellationToken cancellationToken)
    {
        var username = request.Username;

        var usernames = await db.Accounts
            .Where(x => x.Username != username && x.AccountStatus == AccountStatus.Active)
            .Select(x => x.Username).ToListAsync(cancellationToken);

        foreach (var other in usernames)
        {
            await signalRClientHelper.SendToUserAsync(other, "user_offline", new { username });
        }
    }
}