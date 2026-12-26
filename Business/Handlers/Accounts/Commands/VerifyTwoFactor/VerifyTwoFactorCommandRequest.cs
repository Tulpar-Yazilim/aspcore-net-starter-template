using MediatR;

namespace Business.Handlers.Accounts.Commands.VerifyTwoFactor;

/// <summary>Proves the authenticator works and turns two-factor authentication on.</summary>
public class VerifyTwoFactorCommandRequest : IRequest<VerifyTwoFactorCommandResult>
{
    public string Code { get; set; }
}
