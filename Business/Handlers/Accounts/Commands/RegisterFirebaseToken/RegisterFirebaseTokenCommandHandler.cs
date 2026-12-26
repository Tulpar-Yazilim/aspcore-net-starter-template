using Core.Security;
using DataAccess;
using MediatR;
using System.Threading.Tasks;
using System.Threading;

namespace Business.Handlers.Accounts.Commands.RegisterFirebaseToken;

public class RegisterFirebaseTokenCommandHandler(AppDbContext db, CurrentUser user)
    : IRequestHandler<RegisterFirebaseTokenCommandRequest>
{
    public async Task Handle(RegisterFirebaseTokenCommandRequest request, CancellationToken cancellationToken)
    {
        var account = await db.Accounts.GetOrThrowAsync(user.Id, cancellationToken);
        account.FirebaseToken = request.FirebaseToken;
        await db.SaveChangesAsync(cancellationToken);
    }
}
