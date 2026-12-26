using System;
using Core.Security;
using MediatR;

namespace Business.Handlers.Accounts.Commands.DeleteAccount;

[AdminOnly]
public class DeleteAccountCommandRequest : IRequest
{
    public Guid AccountId { get; set; }
}