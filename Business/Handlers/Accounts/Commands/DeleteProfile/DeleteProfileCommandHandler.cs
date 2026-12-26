using Business.Security;
using Core.Security;
using DataAccess;
using MediatR;
using System.Threading.Tasks;
using System.Threading;

namespace Business.Handlers.Accounts.Commands.DeleteProfile;

public class DeleteProfileCommandHandler(AppDbContext db, CurrentUser user, CredentialService credentials, SessionService sessions)
    : IRequestHandler<DeleteProfileCommandRequest>
{
    public async Task Handle(DeleteProfileCommandRequest request, CancellationToken cancellationToken)
    {
        var account = await db.Accounts.GetOrThrowAsync(user.Id, cancellationToken);
        await credentials.ConfirmPasswordAsync(account, request.Password, cancellationToken);

        await sessions.RevokeAllAsync(account.Id, cancellationToken);
        db.Accounts.Remove(account);
        await db.SaveChangesAsync(cancellationToken);
    }
}
