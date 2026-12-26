using Business.Security;
using MediatR;
using System.Threading.Tasks;
using System.Threading;

namespace Business.Handlers.Accounts.Commands.RefreshToken;

public class RefreshTokenCommandHandler(SessionService sessions)
    : IRequestHandler<RefreshTokenCommandRequest, RefreshTokenCommandResult>
{
    public async Task<RefreshTokenCommandResult> Handle(RefreshTokenCommandRequest request, CancellationToken cancellationToken)
    {
        return new RefreshTokenCommandResult
        {
            AccessToken = await sessions.RefreshAsync(request.RefreshToken, cancellationToken)
        };
    }
}
