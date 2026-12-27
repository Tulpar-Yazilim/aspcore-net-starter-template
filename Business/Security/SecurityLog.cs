using System;
using Core.Security;
using Microsoft.Extensions.Logging;

namespace Business.Security;

/// <summary>
/// Signs of an attack, each with the account and the address it came from. Set alerts on the SecurityEvent field.
/// </summary>
public class SecurityLog(ILogger<SecurityLog> logger, CurrentUser caller)
{
    public const string CredentialsRejected = nameof(CredentialsRejected);
    public const string AccountLocked = nameof(AccountLocked);
    public const string RefreshTokenReused = nameof(RefreshTokenReused);

    /// <summary>Without an account the username was unknown. It is not logged: people type passwords there.</summary>
    public void Write(string securityEvent, Guid? accountId) =>
        logger.LogWarning("{SecurityEvent}: account {AccountId}, address {ClientIp}", securityEvent, accountId,
            caller.ClientIp);
}
