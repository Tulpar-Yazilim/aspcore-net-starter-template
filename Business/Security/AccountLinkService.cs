using System;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Business.Helpers;
using Business.Jobs;
using Core.Constants;
using Core.Entities.Concrete;
using Core.Enums;
using Core.Exceptions;
using Core.Utilities.Mail;
using Core.Utilities.Security.Jwt;
using DataAccess;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace Business.Security;

public class AccountLinkOptions
{
    /// <summary>Pages of the client application. They receive ?token= and send it back to the API.</summary>
    public string ResetPasswordUrl { get; set; }

    public string ConfirmEmailUrl { get; set; }
}

/// <summary>
/// Mails links that prove someone reads a mailbox. The token is signed and carries a fingerprint of the password and
/// address at that time: once either changes, by using the link or otherwise, every earlier link is dead.
/// </summary>
public class AccountLinkService(
    AppDbContext db,
    JwtHelper jwt,
    IMailService mail,
    TranslationService translations,
    BackgroundQueue queue,
    HybridCache cache,
    ILogger<AccountLinkService> logger,
    IConfiguration configuration)
{
    public static readonly TimeSpan PasswordLinkLifetime = TimeSpan.FromMinutes(30);
    public static readonly TimeSpan EmailLinkLifetime = TimeSpan.FromHours(24);
    public const int ConfirmationsPerHour = 5; // to one address
    private const int ConfirmationsPerAccount = 3; // of those
    private static readonly TimeSpan MailInterval = TimeSpan.FromMinutes(1);

    private const string ResetPurpose = "reset-password";
    private const string ConfirmPurpose = "confirm-email";
    private const string EmailClaim = "email";
    private const string StampClaim = "stamp";

    private readonly AccountLinkOptions _urls =
        configuration.GetSection("AccountLinks").Get<AccountLinkOptions>() ?? new AccountLinkOptions();

    /// <summary>
    /// Does all of its work after the response: neither the answer nor its timing shows whether the address is known.
    /// </summary>
    public void QueuePasswordReset(string email)
    {
        RequireConfiguration();
        queue.Enqueue((services, token) =>
            services.GetRequiredService<AccountLinkService>().SendPasswordResetAsync(email, token));
    }

    /// <summary>The address is stored only once its owner has opened the link.</summary>
    public void QueueEmailConfirmation(Guid accountId, string email)
    {
        RequireConfiguration();
        queue.Enqueue((services, token) =>
            services.GetRequiredService<AccountLinkService>().SendEmailConfirmationAsync(accountId, email, token));
    }

    /// <summary>Fails before anything is stored or promised. Says nothing about the account.</summary>
    public void RequireConfiguration()
    {
        var smtp = configuration.GetSection("EmailConfiguration").Get<EmailConfiguration>();
        if (string.IsNullOrEmpty(smtp?.SmtpServer) || string.IsNullOrEmpty(smtp.SenderEmail) ||
            string.IsNullOrEmpty(_urls.ResetPasswordUrl) || string.IsNullOrEmpty(_urls.ConfirmEmailUrl))
            throw new ServiceUnavailableException(Messages.MailNotConfigured);
    }

    public async Task<Account> ReadPasswordResetAsync(string token, CancellationToken cancellationToken) =>
        (await ReadAsync(ResetPurpose, token, cancellationToken)).Account;

    public Task<(Account Account, string Email)> ReadEmailConfirmationAsync(string token,
        CancellationToken cancellationToken) =>
        ReadAsync(ConfirmPurpose, token, cancellationToken);

    private async Task SendPasswordResetAsync(string email, CancellationToken cancellationToken)
    {
        var account = await db.Accounts.AsNoTracking().FirstOrDefaultAsync(
            x => x.Email == email && x.AccountStatus == AccountStatus.Active, cancellationToken);
        if (account == null || !await ClaimAsync(ResetPurpose, email, MailInterval, cancellationToken)) return;

        await SendAsync(account, account.Email, _urls.ResetPasswordUrl,
            CreateToken(account, ResetPurpose, account.Email, PasswordLinkLifetime),
            "PasswordResetMailSubject", "Reset your password",
            "PasswordResetMailBody",
            "<p>Hello {username},</p><p><a href=\"{link}\">Choose a new password</a>. The link works once and for " +
            "30 minutes.</p><p>If you did not ask for this, ignore this mail: your password stays as it is.</p>",
            cancellationToken);
    }

    private async Task SendEmailConfirmationAsync(Guid accountId, string email, CancellationToken cancellationToken)
    {
        if (!await MayConfirmAsync(accountId, email, cancellationToken)) return;

        var account = await db.Accounts.AsNoTracking().SingleAsync(x => x.Id == accountId, cancellationToken);
        await SendAsync(account, email, _urls.ConfirmEmailUrl,
            CreateToken(account, ConfirmPurpose, email, EmailLinkLifetime),
            "EmailConfirmationMailSubject", "Confirm your e-mail address",
            "EmailConfirmationMailBody",
            "<p>Hello {username},</p><p><a href=\"{link}\">Confirm this address</a>. The link works for 24 hours.</p>" +
            "<p>If you do not know this account, ignore this mail.</p>",
            cancellationToken);
    }

    /// <summary>
    /// Registering is free, so a limit per account alone would not protect a mailbox. But with a single mail per
    /// address, a stranger's request could use up the one its owner is waiting for: hence several, of which one
    /// account gets only a part. Someone with several accounts can still use them up, for an hour at a time; that is
    /// the price of the limit.
    /// </summary>
    private async Task<bool> MayConfirmAsync(Guid accountId, string email, CancellationToken cancellationToken)
    {
        if (!await ClaimAsync($"{ConfirmPurpose}:{accountId}", email, MailInterval, cancellationToken)) return false;
        if (await ClaimOneOfAsync(ConfirmationsPerAccount, $"{ConfirmPurpose}:{accountId}", email, cancellationToken) &&
            await ClaimOneOfAsync(ConfirmationsPerHour, ConfirmPurpose, email, cancellationToken)) return true;

        logger.LogWarning("Account {AccountId} asked for too many confirmation mails; none was sent.", accountId);
        return false;
    }

    private async Task<bool> ClaimOneOfAsync(int count, string slot, string email, CancellationToken cancellationToken)
    {
        for (var i = 0; i < count; i++)
            if (await ClaimAsync($"{slot}:{i}", email, TimeSpan.FromHours(1), cancellationToken)) return true;
        return false;
    }

    /// <summary>
    /// True for the first caller within the period. The queue works one by one, so requests at once cannot both get it.
    /// ponytail: instances only share this through Redis.
    /// </summary>
    private async Task<bool> ClaimAsync(string slot, string email, TimeSpan period, CancellationToken cancellationToken)
    {
        var claimed = false;
        var address = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(email.ToLowerInvariant())));
        await cache.GetOrCreateAsync($"mail:{slot}:{address}", _ => ValueTask.FromResult(claimed = true),
            new HybridCacheEntryOptions { Expiration = period, LocalCacheExpiration = period },
            cancellationToken: cancellationToken);
        return claimed;
    }

    /// <summary>The texts can be replaced per language in the Translates table.</summary>
    private async Task SendAsync(Account account, string to, string url, string token, string subjectCode,
        string subject, string bodyCode, string body, CancellationToken cancellationToken)
    {
        subject = await translations.GetTextAsync(subjectCode, account.Language, subject, cancellationToken);
        body = await translations.GetTextAsync(bodyCode, account.Language, body, cancellationToken);
        var link = QueryHelpers.AddQueryString(url, "token", token);
        await mail.SendAsync(new EmailMessage
        {
            ToAddresses = [new EmailAddress { Name = account.Username, Address = to }],
            Subject = subject,
            Content = body.Replace("{username}", WebUtility.HtmlEncode(account.Username))
                .Replace("{link}", WebUtility.HtmlEncode(link))
        }, cancellationToken);
    }

    private string CreateToken(Account account, string purpose, string email, TimeSpan lifetime) =>
        new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            claims:
            [
                new Claim(TokenClaims.AccountId, account.Id.ToString()),
                new Claim(EmailClaim, email),
                new Claim(StampClaim, Stamp(account))
            ],
            expires: DateTime.UtcNow.Add(lifetime),
            signingCredentials: new SigningCredentials(Key(purpose), SecurityAlgorithms.HmacSha256)));

    private async Task<(Account Account, string Email)> ReadAsync(string purpose, string token,
        CancellationToken cancellationToken)
    {
        var result = await new JwtSecurityTokenHandler { MapInboundClaims = false }.ValidateTokenAsync(token,
            new TokenValidationParameters
            {
                IssuerSigningKey = Key(purpose),
                ValidateIssuer = false, // the key is used for this purpose only
                ValidateAudience = false,
                ClockSkew = TimeSpan.Zero
            });
        if (!result.IsValid) throw new BadRequestException(Messages.LinkInvalid);

        var id = Guid.Parse((string)result.Claims[TokenClaims.AccountId]);
        var account = await db.Accounts.FirstOrDefaultAsync(
            x => x.Id == id && x.AccountStatus == AccountStatus.Active, cancellationToken);
        if (account == null || (string)result.Claims[StampClaim] != Stamp(account))
            throw new BadRequestException(Messages.LinkInvalid);

        return (account, (string)result.Claims[EmailClaim]);
    }

    private static string Stamp(Account account) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{account.Password}\n{account.Email}")));

    /// <summary>A key per purpose, so one kind of token is never accepted as another or as an access token.</summary>
    private SymmetricSecurityKey Key(string purpose) => new(HMACSHA256.HashData(
        Encoding.UTF8.GetBytes(jwt.Options.SecurityKey), Encoding.UTF8.GetBytes(purpose)));
}
