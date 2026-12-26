using System;

namespace Core.Security;

/// <summary>Put on a MediatR request: only admins may send it. Use it where a grant could escalate rights.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class AdminOnlyAttribute : Attribute;

/// <summary>Put on a MediatR request: admins and accounts granted <paramref name="permission"/> may send it.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class RequiresPermissionAttribute(string permission) : Attribute
{
    public string Permission { get; } = permission;
}
