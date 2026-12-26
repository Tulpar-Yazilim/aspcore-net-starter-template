using Business.Helpers;
using Business.Security;
using Core.Entities.Dtos.Account;
using DataAccess;
using Mapster;
using MediatR;
using System.Threading.Tasks;
using System.Threading;

namespace Business.Handlers.Accounts.Commands.Login;

public class LoginCommandHandler(AppDbContext db, CredentialService credentials, SessionService sessions, MediaUrls media)
    : IRequestHandler<LoginCommandRequest, LoginCommandResult>
{
    public async Task<LoginCommandResult> Handle(LoginCommandRequest request, CancellationToken cancellationToken)
    {
        var account = await credentials.SignInAsync(request.Username, request.Password, request.TwoFactorCode,
            cancellationToken);
        var token = sessions.Start(account);
        await db.SaveChangesAsync(cancellationToken);

        var profile = account.Adapt<AccountProfileDto>();
        profile.PhotoUrl = media.For(account.PhotoUrl);
        return new LoginCommandResult { AccessToken = token, Account = profile };
    }
}
