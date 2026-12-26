using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Core.Enums;
using Core.Utilities.Security.Jwt;
using DataAccess;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;

namespace WebAPI.Security;

/// <summary>
/// A valid signature is not enough: the session must still be open and the account active. Role and permissions
/// come from the same query, so revoking either works at once. Costs one indexed query per request.
/// </summary>
public class SessionTokenEvents(AppDbContext db) : JwtBearerEvents
{
    /// <summary>Browsers cannot set headers on a WebSocket, so the hub accepts the token in the query string.</summary>
    public override Task MessageReceived(MessageReceivedContext context)
    {
        var token = context.Request.Query["access_token"];
        if (!string.IsNullOrEmpty(token) && context.Request.Path.StartsWithSegments(Startup.HubPath))
            context.Token = token;
        return Task.CompletedTask;
    }

    public override async Task TokenValidated(TokenValidatedContext context)
    {
        Guid.TryParse(context.Principal!.FindFirst(TokenClaims.SessionId)?.Value, out var sessionId);
        Guid.TryParse(context.Principal.FindFirst(TokenClaims.AccountId)?.Value, out var accountId);
        var now = DateTime.UtcNow;

        var account = await db.Sessions
            .Where(x => x.Id == sessionId && x.AccountId == accountId && x.RevokedAt == null && x.ExpiresAt > now &&
                        x.Account.AccountStatus == AccountStatus.Active)
            .Select(x => new { x.Account.AccountType, x.Account.Permissions })
            .FirstOrDefaultAsync(context.HttpContext.RequestAborted);
        if (account == null)
        {
            context.Fail("The session has ended.");
            return;
        }

        var identity = (ClaimsIdentity)context.Principal.Identity!;
        identity.AddClaim(new Claim(TokenClaims.Role, account.AccountType.ToString()));
        identity.AddClaims(account.Permissions.Select(p => new Claim(TokenClaims.Permission, p)));
    }
}
