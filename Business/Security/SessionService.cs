using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Core.Constants;
using Core.Entities.Concrete;
using Core.Enums;
using Core.Exceptions;
using Core.Utilities.Security.Jwt;
using DataAccess;
using Microsoft.EntityFrameworkCore;

namespace Business.Security;

/// <summary>Issues, refreshes and revokes sessions. Access tokens are checked against them on every request.</summary>
public class SessionService(AppDbContext db, JwtHelper jwt, SecurityLog security)
{
    /// <summary>Adds the session to the context; the caller saves.</summary>
    public AccessToken Start(Account account)
    {
        var refreshToken = NewRefreshToken();
        var session = new Session
        {
            AccountId = account.Id,
            TokenHash = Hash(refreshToken),
            ExpiresAt = NewExpiry()
        };
        db.Sessions.Add(session);
        return Issue(account, session.Id, refreshToken);
    }

    public async Task<AccessToken> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var hash = Hash(refreshToken);
        var now = DateTime.UtcNow;
        var session = await db.Sessions.AsNoTracking().Include(x => x.Account)
            .FirstOrDefaultAsync(x => (x.TokenHash == hash || x.PreviousTokenHash == hash) && x.RevokedAt == null &&
                                      x.ExpiresAt > now && x.Account.AccountStatus == AccountStatus.Active,
                cancellationToken);
        if (session == null) throw new UnauthorizedException(Messages.RefreshTokenInvalid);

        var newToken = NewRefreshToken();
        var newHash = Hash(newToken);
        var newExpiry = NewExpiry();
        // The hash in the filter makes rotation atomic: of two requests with one token, only one gets through.
        var rotated = await db.Sessions
            .Where(x => x.Id == session.Id && x.TokenHash == hash && x.RevokedAt == null)
            .ExecuteUpdateAsync(set => set
                .SetProperty(x => x.TokenHash, newHash)
                .SetProperty(x => x.PreviousTokenHash, hash)
                .SetProperty(x => x.ExpiresAt, newExpiry), cancellationToken);
        if (rotated == 1) return Issue(session.Account, session.Id, newToken);

        // An already used token: either it was stolen or its owner's was. End the session for both.
        await RevokeAsync(session.Id, cancellationToken);
        security.Write(SecurityLog.RefreshTokenReused, session.AccountId);
        throw new UnauthorizedException(Messages.RefreshTokenInvalid);
    }

    public Task RevokeAsync(Guid sessionId, CancellationToken cancellationToken) =>
        db.Sessions.Where(x => x.Id == sessionId && x.RevokedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.RevokedAt, DateTime.UtcNow), cancellationToken);

    /// <summary>
    /// Signs the account out everywhere, optionally except one session. The caller saves, so this commits
    /// together with the change that made it necessary (new password, deactivation, ...).
    /// </summary>
    public async Task RevokeAllAsync(Guid accountId, CancellationToken cancellationToken, Guid? except = null)
    {
        var sessions = await db.Sessions
            .Where(x => x.AccountId == accountId && x.RevokedAt == null && x.Id != except)
            .ToListAsync(cancellationToken);
        foreach (var session in sessions) session.RevokedAt = DateTime.UtcNow;
    }

    private AccessToken Issue(Account account, Guid sessionId, string refreshToken)
    {
        var (token, expiration) = jwt.CreateToken(account, sessionId);
        return new AccessToken { Token = token, Expiration = expiration, RefreshToken = refreshToken };
    }

    private DateTime NewExpiry() => DateTime.UtcNow.AddDays(jwt.Options.RefreshTokenExpiration);

    private static string NewRefreshToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
