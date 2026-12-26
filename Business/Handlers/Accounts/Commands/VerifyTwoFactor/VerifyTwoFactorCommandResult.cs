using System.Collections.Generic;

namespace Business.Handlers.Accounts.Commands.VerifyTwoFactor;

public class VerifyTwoFactorCommandResult
{
    /// <summary>Each replaces the authenticator code once. Only their hashes are stored, so show them now.</summary>
    public List<string> RecoveryCodes { get; set; }
}
