using System.Threading;
using System.Threading.Tasks;
using Business.Security;
using DataAccess;
using MediatR;

namespace Business.Handlers.Accounts.Commands.ResetForgottenPassword;

public class ResetForgottenPasswordCommandRequest : IRequest
{
    /// <summary>From the mailed link.</summary>
    public string Token { get; set; }

    public string Password { get; set; }
    public string ConfirmPassword { get; set; }
}

/// <summary>Leaves two-factor authentication on: a mailbox replaces the password, not the second factor.</summary>
public class ResetForgottenPasswordCommandHandler(AppDbContext db, AccountLinkService links, SessionService sessions)
    : IRequestHandler<ResetForgottenPasswordCommandRequest>
{
    public async Task Handle(ResetForgottenPasswordCommandRequest request, CancellationToken cancellationToken)
    {
        var account = await links.ReadPasswordResetAsync(request.Token, cancellationToken);
        account.Password = CredentialService.HashPassword(request.Password);
        // With a second factor, the lock also limits guessing its code: a mailbox must not buy new attempts.
        if (!account.TwoFactorEnabled) account.LockedUntil = null;
        await sessions.RevokeAllAsync(account.Id, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }
}
