using System.Linq;
using System.Net;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Extensions;

/// <summary>Allows only the addresses in the "WhiteList" configuration section.</summary>
public class IpControlAttribute : ActionFilterAttribute
{
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        var remoteIp = context.HttpContext.Connection.RemoteIpAddress;
        var allowed = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>()
            .GetSection("WhiteList").Get<string[]>() ?? [];

        if (!allowed.Any(ip => IPAddress.Parse(ip).Equals(remoteIp)))
        {
            context.Result = new StatusCodeResult((int)HttpStatusCode.Forbidden);
            return;
        }

        base.OnActionExecuting(context);
    }
}
