using System.Threading;
using System.Threading.Tasks;
using Business.Security;
using Core.Constants;
using Core.Exceptions;
using Core.Security;
using DataAccess;
using MediatR;

namespace Business.Handlers.Accounts.Commands.DisableTwoFactor;

public class DisableTwoFactorCommandRequest : IRequest
{
    public string Password { get; set; }

    /// <summary>From the authenticator, or a recovery code.</summary>
    public string Code { get; set; }
}

/// <summary>Also the way to a new authenticator or new recovery codes: turn it off, then set it up again.</summary>
public class DisableTwoFactorCommandHandler(AppDbContext db, CurrentUser user, CredentialService credentials)
    : IRequestHandler<DisableTwoFactorCommandRequest>
{
    public async Task Handle(DisableTwoFactorCommandRequest request, CancellationToken cancellationToken)
    {
        var account = await db.Accounts.GetOrThrowAsync(user.Id, cancellationToken);
        await credentials.ConfirmPasswordAsync(account, request.Password, cancellationToken);
        if (!account.TwoFactorEnabled) throw new ConflictException(Messages.TwoFactorNotSetup);
        await credentials.ConfirmCodeAsync(account, request.Code, cancellationToken);

        await db.Entry(account).ReloadAsync(cancellationToken); // ConfirmCodeAsync changed the row
        account.RemoveTwoFactor();
        await db.SaveChangesAsync(cancellationToken);
    }
}
