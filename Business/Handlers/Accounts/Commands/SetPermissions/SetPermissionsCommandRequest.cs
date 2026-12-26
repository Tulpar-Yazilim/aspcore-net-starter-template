using System;
using System.Collections.Generic;
using Core.Security;
using MediatR;

namespace Business.Handlers.Accounts.Commands.SetPermissions;

/// <summary>Replaces everything granted to the account.</summary>
[AdminOnly]
public class SetPermissionsCommandRequest : IRequest
{
    public Guid AccountId { get; set; }

    public List<string> Permissions { get; set; }
}
