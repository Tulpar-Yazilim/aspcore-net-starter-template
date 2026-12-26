using System;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Core.Entities.Concrete;
using Core.Utilities.Security.Encyption;
using Microsoft.Extensions.Configuration;

namespace Core.Utilities.Security.Jwt;

public class JwtHelper(IConfiguration configuration)
{
    public TokenOptions Options { get; } = configuration.GetSection("TokenOptions").Get<TokenOptions>();

    /// <summary>Identifies the account and session only; rights are looked up per request.</summary>
    public (string Token, DateTime Expiration) CreateToken(Account account, Guid sessionId)
    {
        var expiration = DateTime.UtcNow.AddMinutes(Options.AccessTokenExpiration);
        var token = new JwtSecurityToken(
            Options.Issuer,
            Options.Audience,
            [
                new Claim(TokenClaims.AccountId, account.Id.ToString()),
                new Claim(TokenClaims.SessionId, sessionId.ToString()),
                new Claim(TokenClaims.Username, account.Username)
            ],
            notBefore: DateTime.UtcNow,
            expires: expiration,
            signingCredentials: SigningCredentialsHelper.CreateSigningCredentials(
                SecurityKeyHelper.CreateSecurityKey(Options.SecurityKey)));

        return (new JwtSecurityTokenHandler().WriteToken(token), expiration);
    }
}
