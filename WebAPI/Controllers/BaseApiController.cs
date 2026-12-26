using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using WebAPI.Errors;

namespace WebAPI.Controllers;

/// <summary>
/// Actions send a request and return its result: 200 with the value, or 204 when there is none. Failures are
/// exceptions, which become an <see cref="ApiProblem"/>. Every endpoint needs a token unless [AllowAnonymous].
/// </summary>
[Authorize]
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public abstract class BaseApiController : ControllerBase
{
    /// <summary>Dispatches to the handlers in Business.</summary>
    protected IMediator Mediator => HttpContext.RequestServices.GetRequiredService<IMediator>();
}
