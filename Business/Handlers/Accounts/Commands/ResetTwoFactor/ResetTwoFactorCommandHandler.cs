using Business.Security;
using DataAccess;
using MediatR;
using System.Threading.Tasks;
using System.Threading;

namespace Business.Handlers.Accounts.Commands.ResetTwoFactor;

public class ResetTwoFactorCommandHandler(AppDbContext db, SessionService sessions)
    : IRequestHandler<ResetTwoFactorCommandRequest>
{
    public async Task Handle(ResetTwoFactorCommandRequest request, CancellationToken cancellationToken)
    {
        var account = await db.Accounts.GetOrThrowAsync(request.AccountId, cancellationToken);
        account.TwoFactorEnabled = false;
        account.TwoFactorSecretKey = null;
        account.Last2FaVerifiedAt = null;
        await sessions.RevokeAllAsync(account.Id, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }
}
