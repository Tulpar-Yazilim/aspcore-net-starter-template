using Business.Security;
using Core.Constants;
using Core.Entities.Concrete;
using Core.Enums;
using Core.Exceptions;
using DataAccess;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using System.Threading;

namespace Business.Handlers.Accounts.Commands.CreateAccount;

public class CreateAccountCommandHandler(AppDbContext db)
    : IRequestHandler<CreateAccountCommandRequest, CreateAccountCommandResult>
{
    public async Task<CreateAccountCommandResult> Handle(CreateAccountCommandRequest request, CancellationToken cancellationToken)
    {
        if (await db.Accounts.IgnoreQueryFilters().AnyAsync(x => x.Username == request.Username, cancellationToken))
            throw new ConflictException(Messages.AccountAlreadyHave);

        var account = new Account
        {
            AccountType = request.AccountType ?? AccountType.User,
            Username = request.Username,
            AccountStatus = AccountStatus.Active,
            Password = CredentialService.HashPassword(request.Password)
        };
        db.Accounts.Add(account);
        await db.SaveChangesAsync(cancellationToken);

        return new CreateAccountCommandResult { AccountId = account.Id };
    }
}
