using Business.Security;
using DataAccess;
using MediatR;
using System.Threading.Tasks;
using System.Threading;

namespace Business.Handlers.Accounts.Commands.ResetPassword;

public class ResetPasswordCommandHandler(AppDbContext db, SessionService sessions)
    : IRequestHandler<ResetPasswordCommandRequest>
{
    public async Task Handle(ResetPasswordCommandRequest request, CancellationToken cancellationToken)
    {
        var account = await db.Accounts.GetOrThrowAsync(request.AccountId, cancellationToken);
        account.Password = CredentialService.HashPassword(request.Password);
        account.LockedUntil = null;
        await sessions.RevokeAllAsync(account.Id, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }
}
