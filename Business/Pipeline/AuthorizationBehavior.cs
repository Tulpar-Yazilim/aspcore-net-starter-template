using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Core.Constants;
using Core.Exceptions;
using Core.Security;
using MediatR;

namespace Business.Pipeline;

/// <summary>Enforces [AdminOnly] and [RequiresPermission]. Runs first, before validation and the handler.</summary>
public class AuthorizationBehavior<TRequest, TResponse>(CurrentUser user) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private static readonly bool AdminOnly = typeof(TRequest).IsDefined(typeof(AdminOnlyAttribute));

    private static readonly string Permission =
        typeof(TRequest).GetCustomAttributes<RequiresPermissionAttribute>().SingleOrDefault()?.Permission;

    public Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (AdminOnly || Permission != null)
        {
            if (!user.IsAuthenticated) throw new UnauthorizedException(Messages.Unauthorized);
            if (AdminOnly && !user.IsAdmin) throw new ForbiddenException();
            if (Permission != null && !user.Has(Permission)) throw new ForbiddenException();
        }

        return next(cancellationToken);
    }
}
