using Business.Helpers;
using Business.Security;
using Core.Constants;
using Core.Exceptions;
using Core.Security;
using DataAccess;
using MediatR;
using OtpNet;
using System.Threading.Tasks;
using System.Threading;
using System;

namespace Business.Handlers.Accounts.Commands.SetupTwoFactor;

public class SetupTwoFactorCommandHandler(
    AppDbContext db,
    CurrentUser user,
    CredentialService credentials,
    SecretProtector secrets)
    : IRequestHandler<SetupTwoFactorCommandRequest, SetupTwoFactorCommandResult>
{
    public async Task<SetupTwoFactorCommandResult> Handle(SetupTwoFactorCommandRequest request, CancellationToken cancellationToken)
    {
        var account = await db.Accounts.GetOrThrowAsync(user.Id, cancellationToken);
        await credentials.ConfirmPasswordAsync(account, request.Password, cancellationToken);
        // Never show the secret of an active authenticator again: whoever sees it can copy the second factor.
        if (account.TwoFactorEnabled) throw new ConflictException(Messages.TwoFactorAlreadyEnabled);

        var secret = Base32Encoding.ToString(KeyGeneration.GenerateRandomKey(20)); // 160-bit
        account.TwoFactorSecretKey = secrets.Protect(secret, account.Id);
        await db.SaveChangesAsync(cancellationToken);

        var issuer = Uri.EscapeDataString(GlobalConfig.ApplicationName);
        var url = $"otpauth://totp/{issuer}:{Uri.EscapeDataString(account.Username)}" +
                  $"?secret={secret}&issuer={issuer}";
        return new SetupTwoFactorCommandResult
        {
            QrCode = QrCodeHelper.GenerateQrCodeBase64(url),
            SecretKey = secret
        };
    }
}
