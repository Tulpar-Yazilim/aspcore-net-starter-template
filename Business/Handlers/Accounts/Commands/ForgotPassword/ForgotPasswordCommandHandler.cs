using System.Threading;
using System.Threading.Tasks;
using Business.Security;
using MediatR;

namespace Business.Handlers.Accounts.Commands.ForgotPassword;

/// <summary>Succeeds for unknown addresses too.</summary>
public class ForgotPasswordCommandRequest : IRequest
{
    public string Email { get; set; }
}

public class ForgotPasswordCommandHandler(AccountLinkService links) : IRequestHandler<ForgotPasswordCommandRequest>
{
    public Task Handle(ForgotPasswordCommandRequest request, CancellationToken cancellationToken)
    {
        links.QueuePasswordReset(request.Email);
        return Task.CompletedTask;
    }
}
