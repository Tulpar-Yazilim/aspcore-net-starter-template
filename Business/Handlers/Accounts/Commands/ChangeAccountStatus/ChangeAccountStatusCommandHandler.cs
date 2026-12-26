using Business.Security;
using Core.Enums;
using DataAccess;
using MediatR;
using System.Threading.Tasks;
using System.Threading;

namespace Business.Handlers.Accounts.Commands.ChangeAccountStatus;

public class ChangeAccountStatusCommandHandler(AppDbContext db, SessionService sessions)
    : IRequestHandler<ChangeAccountStatusCommandRequest>
{
    public async Task Handle(ChangeAccountStatusCommandRequest request, CancellationToken cancellationToken)
    {
        var account = await db.Accounts.GetOrThrowAsync(request.AccountId, cancellationToken);
        account.AccountStatus = request.Status;
        if (request.Status != AccountStatus.Active) await sessions.RevokeAllAsync(account.Id, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }
}
