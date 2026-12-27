#nullable enable
using System;
using System.Security.Claims;
using Core.Constants;
using Core.Enums;
using Core.Exceptions;
using Core.Utilities.Security.Jwt;
using Microsoft.AspNetCore.Http;

namespace Core.Security;

/// <summary>
/// The signed-in caller. Role and permissions are read from the database on every request
/// (see SessionTokenEvents in WebAPI), so a change applies at once and not when the token expires.
/// </summary>
public class CurrentUser(IHttpContextAccessor accessor)
{
    private ClaimsPrincipal? User => accessor.HttpContext?.User;

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated == true;
    public Guid? IdOrNull => Guid.TryParse(User?.FindFirst(TokenClaims.AccountId)?.Value, out var id) ? id : null;
    public Guid Id => IdOrNull ?? throw new UnauthorizedException(Messages.Unauthorized);

    public Guid SessionId => Guid.TryParse(User?.FindFirst(TokenClaims.SessionId)?.Value, out var id)
        ? id
        : throw new UnauthorizedException(Messages.Unauthorized);

    public string? Username => User?.FindFirst(TokenClaims.Username)?.Value;
    public bool IsAdmin => IsAuthenticated && User!.IsInRole(nameof(AccountType.Admin));
    public string? CorrelationId => accessor.HttpContext?.TraceIdentifier;
    public string? ClientIp => accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    public bool Has(string permission) =>
        IsAdmin || (IsAuthenticated && User!.HasClaim(TokenClaims.Permission, permission));
}
