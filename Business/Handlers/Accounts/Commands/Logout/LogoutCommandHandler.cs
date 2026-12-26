using Business.Security;
using Core.Security;
using MediatR;
using System.Threading.Tasks;
using System.Threading;

namespace Business.Handlers.Accounts.Commands.Logout;

public class LogoutCommandHandler(CurrentUser user, SessionService sessions)
    : IRequestHandler<LogoutCommandRequest>
{
    public async Task Handle(LogoutCommandRequest request, CancellationToken cancellationToken)
    {
        await sessions.RevokeAsync(user.SessionId, cancellationToken);
    }
}
