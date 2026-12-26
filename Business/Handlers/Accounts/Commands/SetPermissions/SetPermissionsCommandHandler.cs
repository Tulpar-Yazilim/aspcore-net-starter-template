using DataAccess;
using MediatR;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;

namespace Business.Handlers.Accounts.Commands.SetPermissions;

public class SetPermissionsCommandHandler(AppDbContext db)
    : IRequestHandler<SetPermissionsCommandRequest>
{
    public async Task Handle(SetPermissionsCommandRequest request, CancellationToken cancellationToken)
    {
        var account = await db.Accounts.GetOrThrowAsync(request.AccountId, cancellationToken);
        account.Permissions = request.Permissions.Distinct().ToList();
        await db.SaveChangesAsync(cancellationToken);
    }
}
