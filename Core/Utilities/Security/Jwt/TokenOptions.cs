namespace Core.Utilities.Security.Jwt;

public class TokenOptions
{
    public string Audience { get; set; }
    public string Issuer { get; set; }

    /// <summary>Minutes.</summary>
    public int AccessTokenExpiration { get; set; }

    /// <summary>Days. Every refresh extends the session by this much.</summary>
    public int RefreshTokenExpiration { get; set; } = 1;

    public string SecurityKey { get; set; }
}
