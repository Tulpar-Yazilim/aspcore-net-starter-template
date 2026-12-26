using Business.Security;
using Core.Constants;
using Core.Exceptions;
using Core.Security;
using DataAccess;
using MediatR;
using System.Threading.Tasks;
using System.Threading;

namespace Business.Handlers.Accounts.Commands.VerifyTwoFactor;

public class VerifyTwoFactorCommandHandler(AppDbContext db, CurrentUser user, CredentialService credentials)
    : IRequestHandler<VerifyTwoFactorCommandRequest, VerifyTwoFactorCommandResult>
{
    public async Task<VerifyTwoFactorCommandResult> Handle(VerifyTwoFactorCommandRequest request,
        CancellationToken cancellationToken)
    {
        var account = await db.Accounts.GetOrThrowAsync(user.Id, cancellationToken);
        if (account.TwoFactorEnabled) throw new ConflictException(Messages.TwoFactorAlreadyEnabled);
        if (account.TwoFactorSecretKey == null) throw new ConflictException(Messages.TwoFactorNotSetup);
        if (!await credentials.TryUseCodeAsync(account, request.Code, cancellationToken))
            throw new BadRequestException(Messages.OtpCodeInvalid);

        await db.Entry(account).ReloadAsync(cancellationToken); // TryUseCodeAsync changed the row
        account.TwoFactorEnabled = true;
        var codes = CredentialService.IssueRecoveryCodes(account);
        await db.SaveChangesAsync(cancellationToken);
        return new VerifyTwoFactorCommandResult { RecoveryCodes = codes };
    }
}
