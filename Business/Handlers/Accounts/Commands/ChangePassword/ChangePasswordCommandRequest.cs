using MediatR;

namespace Business.Handlers.Accounts.Commands.ChangePassword;

public class ChangePasswordCommandRequest : IRequest
{ 
    public string CurrentPassword { get; set; }
    public string NewPassword { get; set; }
    public string ConfirmNewPassword { get; set; }
}