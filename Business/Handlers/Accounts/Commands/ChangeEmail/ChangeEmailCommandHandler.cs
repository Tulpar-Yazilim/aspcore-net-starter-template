using System.Threading;
using System.Threading.Tasks;
using Business.Security;
using Core.Security;
using DataAccess;
using MediatR;

namespace Business.Handlers.Accounts.Commands.ChangeEmail;

public class ChangeEmailCommandRequest : IRequest
{
    public string Email { get; set; }
    public string Password { get; set; }
}

/// <summary>Whoever controls the address can reset the password, hence the password here.</summary>
public class ChangeEmailCommandHandler(
    AppDbContext db,
    CurrentUser user,
    CredentialService credentials,
    AccountLinkService links) : IRequestHandler<ChangeEmailCommandRequest>
{
    public async Task Handle(ChangeEmailCommandRequest request, CancellationToken cancellationToken)
    {
        var account = await db.Accounts.GetOrThrowAsync(user.Id, cancellationToken);
        await credentials.ConfirmPasswordAsync(account, request.Password, cancellationToken);
        links.QueueEmailConfirmation(account.Id, request.Email);
    }
}
