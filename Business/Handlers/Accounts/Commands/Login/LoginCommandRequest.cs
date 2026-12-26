using MediatR;

namespace Business.Handlers.Accounts.Commands.Login;

public class LoginCommandRequest : IRequest<LoginCommandResult>
{
    public string Username { get; set; }
    public string Password { get; set; }
    public string DeviceId { get; set; } 
    /// <summary>Required once two-factor authentication is on; its absence gives TwoFactorVerifyRequired.</summary>
    public string TwoFactorCode { get; set; }

    public string PublicKey { get; set; }
}