using MediatR;

namespace Business.Handlers.Accounts.Commands.Login;

public class LoginCommandRequest : IRequest<LoginCommandResult>
{
    public string Username { get; set; }
    public string Password { get; set; }
    public string DeviceId { get; set; } 
    /// <summary>From the authenticator, or a recovery code. Without it, an account with two-factor authentication
    /// answers TwoFactorVerifyRequired.</summary>
    public string TwoFactorCode { get; set; }

    public string PublicKey { get; set; }
}