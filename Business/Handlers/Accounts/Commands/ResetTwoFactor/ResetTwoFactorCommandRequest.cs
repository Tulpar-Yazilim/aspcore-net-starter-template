using System;
using Core.Security;
using MediatR;

namespace Business.Handlers.Accounts.Commands.ResetTwoFactor;

[AdminOnly]
public class ResetTwoFactorCommandRequest : IRequest
{
    public Guid AccountId { get; set; }
}