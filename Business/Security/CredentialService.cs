using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Core.Constants;
using Core.Entities.Concrete;
using Core.Enums;
using Core.Exceptions;
using DataAccess;
using Microsoft.EntityFrameworkCore;
using OtpNet;

namespace Business.Security;

/// <summary>Checks passwords and authenticator codes, and locks an account after repeated failures.</summary>
public class CredentialService(AppDbContext db, SecretProtector secrets, SecurityLog security)
{
    public const int MaxFailedAttempts = 5;
    public const int RecoveryCodeCount = 10;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    // Compared against when the account does not exist, so both cases take the same time.
    private static readonly string DummyHash = HashPassword(Guid.NewGuid().ToString());

    public static string HashPassword(string password) => BCrypt.Net.BCrypt.HashPassword(password);

    /// <summary>
    /// Returns the account, or throws InvalidCredentials for an unknown user, a wrong password and a locked
    /// account alike: the response must not reveal which usernames exist.
    /// </summary>
    public async Task<Account> SignInAsync(string username, string password, string twoFactorCode,
        CancellationToken cancellationToken)
    {
        var account = await db.Accounts.FirstOrDefaultAsync(
            x => x.Username == username && x.AccountStatus == AccountStatus.Active, cancellationToken);

        var passwordMatches = BCrypt.Net.BCrypt.Verify(password, account?.Password ?? DummyHash);
        if (account == null || account.LockedUntil > DateTime.UtcNow)
        {
            security.Write(SecurityLog.CredentialsRejected, account?.Id);
            throw new UnauthorizedException(Messages.InvalidCredentials);
        }

        if (!passwordMatches)
        {
            await RecordFailureAsync(account.Id, cancellationToken);
            throw new UnauthorizedException(Messages.InvalidCredentials);
        }

        if (account.TwoFactorEnabled)
        {
            if (string.IsNullOrWhiteSpace(twoFactorCode))
                throw new UnauthorizedException(Messages.TwoFactorVerifyRequired);
            if (!await TryUseCodeAsync(account, twoFactorCode, cancellationToken))
            {
                await RecordFailureAsync(account.Id, cancellationToken);
                throw new UnauthorizedException(Messages.OtpCodeInvalid);
            }
        }

        if (account.FailedLoginAttempts > 0)
            await db.Accounts.Where(x => x.Id == account.Id).ExecuteUpdateAsync(
                set => set.SetProperty(x => x.FailedLoginAttempts, 0), cancellationToken);

        return account;
    }

    /// <summary>For a signed-in owner confirming a sensitive action. Failures count towards the lockout too.</summary>
    public async Task ConfirmPasswordAsync(Account account, string password, CancellationToken cancellationToken)
    {
        if (account.LockedUntil > DateTime.UtcNow)
        {
            security.Write(SecurityLog.CredentialsRejected, account.Id);
            throw new BadRequestException(Messages.PasswordError);
        }

        if (BCrypt.Net.BCrypt.Verify(password, account.Password)) return;

        await RecordFailureAsync(account.Id, cancellationToken);
        throw new BadRequestException(Messages.PasswordError);
    }

    /// <summary>Like ConfirmPasswordAsync, for the second factor. Changes the row: reload the account after it.</summary>
    public async Task ConfirmCodeAsync(Account account, string code, CancellationToken cancellationToken)
    {
        if (await TryUseCodeAsync(account, code, cancellationToken)) return;

        await RecordFailureAsync(account.Id, cancellationToken);
        throw new BadRequestException(Messages.OtpCodeInvalid);
    }

    /// <summary>
    /// Takes a code from the authenticator or a recovery code. Each is accepted once, even when two requests send it
    /// at the same time.
    /// </summary>
    public async Task<bool> TryUseCodeAsync(Account account, string code, CancellationToken cancellationToken)
    {
        if (code.Length > 6) return await TryUseRecoveryCodeAsync(account, code, cancellationToken);

        var totp = new Totp(Base32Encoding.ToBytes(secrets.Unprotect(account.TwoFactorSecretKey, account.Id)));
        if (!totp.VerifyTotp(code, out var step, VerificationWindow.RfcSpecifiedNetworkDelay)) return false;

        return await db.Accounts.Where(x => x.Id == account.Id && x.TwoFactorLastStep < step)
            .ExecuteUpdateAsync(set => set
                .SetProperty(x => x.TwoFactorLastStep, step)
                .SetProperty(x => x.Last2FaVerifiedAt, DateTime.UtcNow), cancellationToken) == 1;
    }

    /// <summary>Replaces the recovery codes of the account; the caller saves. Returns them for the owner to keep.</summary>
    public static List<string> IssueRecoveryCodes(Account account)
    {
        var codes = Enumerable.Range(0, RecoveryCodeCount)
            .Select(_ => Base32Encoding.ToString(RandomNumberGenerator.GetBytes(10))) // 80 bits, 16 characters
            .ToList();
        account.RecoveryCodes = codes.Select(HashRecoveryCode).ToList();
        return codes.Select(x => string.Join('-', x.Chunk(4).Select(part => new string(part)))).ToList();
    }

    private async Task<bool> TryUseRecoveryCodeAsync(Account account, string code, CancellationToken cancellationToken)
    {
        var hash = HashRecoveryCode(code);
        var count = account.RecoveryCodes.Count;
        var left = account.RecoveryCodes.Where(x => x != hash).ToList();
        // The count makes sure that two codes used at once cannot bring each other back.
        return await db.Accounts
            .Where(x => x.Id == account.Id && x.RecoveryCodes.Contains(hash) && x.RecoveryCodes.Count == count)
            .ExecuteUpdateAsync(set => set
                .SetProperty(x => x.RecoveryCodes, left)
                .SetProperty(x => x.Last2FaVerifiedAt, DateTime.UtcNow), cancellationToken) == 1;
    }

    // A plain hash is enough: unlike a password, 80 random bits cannot be guessed from it.
    private static string HashRecoveryCode(string code) => Convert.ToHexString(SHA256.HashData(
        Encoding.UTF8.GetBytes(code.Replace("-", "").Replace(" ", "").ToUpperInvariant())));

    // ponytail: the lock is per account, so someone who knows a username can keep its owner locked out (the "auth"
    // rate limit slows that down). Track failures per account + IP if it becomes a problem.
    private async Task RecordFailureAsync(Guid accountId, CancellationToken cancellationToken)
    {
        DateTime? lockUntil = DateTime.UtcNow.Add(LockoutDuration);
        await db.Accounts.Where(x => x.Id == accountId).ExecuteUpdateAsync(set => set
            .SetProperty(x => x.LockedUntil,
                x => x.FailedLoginAttempts + 1 >= MaxFailedAttempts ? lockUntil : x.LockedUntil)
            .SetProperty(x => x.FailedLoginAttempts,
                x => x.FailedLoginAttempts + 1 >= MaxFailedAttempts ? 0 : x.FailedLoginAttempts + 1), cancellationToken);

        // Asked of the database: of several attempts at once, any could have been the one that locked the account.
        var locked = await db.Accounts.AnyAsync(x => x.Id == accountId && x.LockedUntil > DateTime.UtcNow,
            cancellationToken);
        security.Write(locked ? SecurityLog.AccountLocked : SecurityLog.CredentialsRejected, accountId);
    }
}
