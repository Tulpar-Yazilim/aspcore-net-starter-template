using Business.Security;
using DataAccess;
using MediatR;
using System.Threading.Tasks;
using System.Threading;

namespace Business.Handlers.Accounts.Commands.DeleteAccount;

public class DeleteAccountCommandHandler(AppDbContext db, SessionService sessions)
    : IRequestHandler<DeleteAccountCommandRequest>
{
    public async Task Handle(DeleteAccountCommandRequest request, CancellationToken cancellationToken)
    {
        var account = await db.Accounts.GetOrThrowAsync(request.AccountId, cancellationToken);
        await sessions.RevokeAllAsync(account.Id, cancellationToken);
        db.Accounts.Remove(account);
        await db.SaveChangesAsync(cancellationToken);
    }
}
