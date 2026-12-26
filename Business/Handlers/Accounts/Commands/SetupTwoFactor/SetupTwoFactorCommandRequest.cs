using MediatR;

namespace Business.Handlers.Accounts.Commands.SetupTwoFactor;

/// <summary>Creates a secret for the signed-in account. It takes effect after verify-two-factor.</summary>
public class SetupTwoFactorCommandRequest : IRequest<SetupTwoFactorCommandResult>
{
    public string Password { get; set; }
}
