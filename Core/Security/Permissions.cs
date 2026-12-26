using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Core.Security;

/// <summary>
/// Everything that can be granted to a non-admin account. Admins hold all of them implicitly.
/// Add a constant here and put [RequiresPermission(Permissions.X)] on the request.
/// </summary>
public static class Permissions
{
    public const string TranslatesManage = "translates.manage";
    public const string AuditLogsRead = "audit-logs.read";

    public static readonly IReadOnlySet<string> All = typeof(Permissions)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(f => f.IsLiteral)
        .Select(f => (string)f.GetRawConstantValue())
        .ToHashSet();
}
