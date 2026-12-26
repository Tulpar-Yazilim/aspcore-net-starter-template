using MediatR;

namespace Business.Handlers.Accounts.Commands.RefreshToken;

public class RefreshTokenCommandRequest : IRequest<RefreshTokenCommandResult>
{
    public string RefreshToken { get; set; }
}