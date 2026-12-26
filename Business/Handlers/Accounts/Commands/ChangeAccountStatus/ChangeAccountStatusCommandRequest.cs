using System;
using Core.Security;
using Core.Enums;
using MediatR;

namespace Business.Handlers.Accounts.Commands.ChangeAccountStatus;

[AdminOnly]
public class ChangeAccountStatusCommandRequest : IRequest
{
    public Guid AccountId { get; set; }
    public AccountStatus Status { get; set; }
}