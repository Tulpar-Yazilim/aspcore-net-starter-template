using System;
using Core.Security;
using MediatR;

namespace Business.Handlers.Accounts.Commands.ResetPassword;

[AdminOnly]
public class ResetPasswordCommandRequest : IRequest
{
    public Guid AccountId { get; set; }
    public string Password { get; set; }
    public string ConfirmPassword { get; set; }
}