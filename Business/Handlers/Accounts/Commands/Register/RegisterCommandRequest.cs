using MediatR;

namespace Business.Handlers.Accounts.Commands.Register;

public class RegisterCommandRequest : IRequest<RegisterCommandResult>
{
    public string Username { get; set; }

    /// <summary>Optional. Part of the account once the mailed link has been opened; needed for forgot-password.</summary>
    public string Email { get; set; }

    public string Password { get; set; }
    public string ConfirmPassword { get; set; }
    public string DeviceId { get; set; } 
    public string FirebaseToken { get; set; }
    public string PublicKey { get; set; }
}