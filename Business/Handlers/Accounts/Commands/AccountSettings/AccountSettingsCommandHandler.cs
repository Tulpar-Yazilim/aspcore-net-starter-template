using Core.Entities.Dtos.Account;
using Core.Security;
using DataAccess;
using Mapster;
using MediatR;
using System.Threading.Tasks;
using System.Threading;

namespace Business.Handlers.Accounts.Commands.AccountSettings;

public class AccountSettingsCommandHandler(AppDbContext db, CurrentUser user)
    : IRequestHandler<AccountSettingsCommandRequest, AccountDto>
{
    public async Task<AccountDto> Handle(AccountSettingsCommandRequest request, CancellationToken cancellationToken)
    {
        var account = await db.Accounts.GetOrThrowAsync(user.Id, cancellationToken);
        account.EnablePushNotifications = request.EnablePushNotifications;
        await db.SaveChangesAsync(cancellationToken);
        return account.Adapt<AccountDto>();
    }
}
