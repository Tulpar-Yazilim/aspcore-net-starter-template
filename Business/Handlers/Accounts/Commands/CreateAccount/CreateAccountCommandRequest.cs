using Core.Security;
using Core.Enums;
using MediatR;

namespace Business.Handlers.Accounts.Commands.CreateAccount;

[AdminOnly]
public class CreateAccountCommandRequest : IRequest<CreateAccountCommandResult>
{
    public AccountType? AccountType { get; set; }
    public string Username { get; set; }
    public string Password { get; set; }
    public string ConfirmPassword { get; set; }
}