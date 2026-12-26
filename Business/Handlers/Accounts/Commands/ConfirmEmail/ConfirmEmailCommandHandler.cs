using System.Threading;
using System.Threading.Tasks;
using Business.Security;
using Core.Constants;
using Core.Exceptions;
using DataAccess;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Business.Handlers.Accounts.Commands.ConfirmEmail;

public class ConfirmEmailCommandRequest : IRequest
{
    /// <summary>From the mailed link.</summary>
    public string Token { get; set; }
}

public class ConfirmEmailCommandHandler(AppDbContext db, AccountLinkService links)
    : IRequestHandler<ConfirmEmailCommandRequest>
{
    public async Task Handle(ConfirmEmailCommandRequest request, CancellationToken cancellationToken)
    {
        var (account, email) = await links.ReadEmailConfirmationAsync(request.Token, cancellationToken);
        if (await db.Accounts.AnyAsync(x => x.Email == email && x.Id != account.Id, cancellationToken))
            throw new ConflictException(Messages.EmailAlreadyUsed);

        account.Email = email;
        await db.SaveChangesAsync(cancellationToken);
    }
}
