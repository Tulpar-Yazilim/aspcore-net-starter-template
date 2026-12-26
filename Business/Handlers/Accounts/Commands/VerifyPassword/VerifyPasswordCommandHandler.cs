using Business.Security;
using Core.Security;
using DataAccess;
using MediatR;
using System.Threading.Tasks;
using System.Threading;

namespace Business.Handlers.Accounts.Commands.VerifyPassword;

public class VerifyPasswordCommandHandler(AppDbContext db, CurrentUser user, CredentialService credentials)
    : IRequestHandler<VerifyPasswordCommandRequest>
{
    public async Task Handle(VerifyPasswordCommandRequest request, CancellationToken cancellationToken)
    {
        var account = await db.Accounts.GetOrThrowAsync(user.Id, cancellationToken);
        await credentials.ConfirmPasswordAsync(account, request.Password, cancellationToken);
    }
}
