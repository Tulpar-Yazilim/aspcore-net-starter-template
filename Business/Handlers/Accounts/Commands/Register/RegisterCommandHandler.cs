using Business.Security;
using Core.Constants;
using Core.Entities.Concrete;
using Core.Entities.Dtos.Account;
using Core.Enums;
using Core.Exceptions;
using DataAccess;
using Mapster;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using System.Threading;

namespace Business.Handlers.Accounts.Commands.Register;

public class RegisterCommandHandler(AppDbContext db, SessionService sessions, AccountLinkService links)
    : IRequestHandler<RegisterCommandRequest, RegisterCommandResult>
{
    public async Task<RegisterCommandResult> Handle(RegisterCommandRequest request, CancellationToken cancellationToken)
    {
        var withEmail = !string.IsNullOrEmpty(request.Email);
        if (withEmail) links.RequireConfiguration();

        // Deleted accounts keep their username. Two simultaneous requests are caught by the unique index.
        if (await db.Accounts.IgnoreQueryFilters().AnyAsync(x => x.Username == request.Username, cancellationToken))
            throw new ConflictException(Messages.AccountAlreadyHave);

        var account = new Account
        {
            AccountType = AccountType.User,
            Username = request.Username,
            AccountStatus = AccountStatus.Active,
            Password = CredentialService.HashPassword(request.Password),
            FirebaseToken = request.FirebaseToken
        };
        db.Accounts.Add(account);
        var token = sessions.Start(account);
        await db.SaveChangesAsync(cancellationToken);
        if (withEmail) links.QueueEmailConfirmation(account.Id, request.Email);

        return new RegisterCommandResult { AccessToken = token, Account = account.Adapt<AccountDto>() };
    }
}
