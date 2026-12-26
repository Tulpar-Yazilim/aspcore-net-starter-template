using Core.Security;
using DataAccess;
using MediatR;
using System.Threading.Tasks;
using System.Threading;

namespace Business.Handlers.Accounts.Commands.ChangeLanguage;

public class ChangeLanguageCommandHandler(AppDbContext db, CurrentUser user)
    : IRequestHandler<ChangeLanguageCommandRequest>
{
    public async Task Handle(ChangeLanguageCommandRequest request, CancellationToken cancellationToken)
    {
        var account = await db.Accounts.GetOrThrowAsync(user.Id, cancellationToken);
        account.Language = request.Language.ToLowerInvariant();
        await db.SaveChangesAsync(cancellationToken);
    }
}
