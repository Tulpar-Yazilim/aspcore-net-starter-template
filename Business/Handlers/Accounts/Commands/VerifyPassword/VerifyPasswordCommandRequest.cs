using MediatR;

namespace Business.Handlers.Accounts.Commands.VerifyPassword;

public class VerifyPasswordCommandRequest : IRequest
{
    public string Password { get; set; }
}