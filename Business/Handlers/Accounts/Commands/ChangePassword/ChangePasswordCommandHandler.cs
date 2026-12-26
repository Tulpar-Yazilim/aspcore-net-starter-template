using Business.Security;
using Core.Security;
using DataAccess;
using MediatR;
using System.Threading.Tasks;
using System.Threading;

namespace Business.Handlers.Accounts.Commands.ChangePassword;

public class ChangePasswordCommandHandler(AppDbContext db, CurrentUser user, CredentialService credentials, SessionService sessions)
    : IRequestHandler<ChangePasswordCommandRequest>
{
    public async Task Handle(ChangePasswordCommandRequest request, CancellationToken cancellationToken)
    {
        var account = await db.Accounts.GetOrThrowAsync(user.Id, cancellationToken);
        await credentials.ConfirmPasswordAsync(account, request.CurrentPassword, cancellationToken);

        account.Password = CredentialService.HashPassword(request.NewPassword);
        await sessions.RevokeAllAsync(account.Id, cancellationToken, except: user.SessionId);
        await db.SaveChangesAsync(cancellationToken);
    }
}
