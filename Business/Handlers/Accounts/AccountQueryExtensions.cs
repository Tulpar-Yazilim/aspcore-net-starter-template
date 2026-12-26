using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Core.Constants;
using Core.Entities.Concrete;
using Core.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Business.Handlers.Accounts;

public static class AccountQueryExtensions
{
    public static async Task<Account> GetOrThrowAsync(this IQueryable<Account> accounts, Guid id,
        CancellationToken cancellationToken) =>
        await accounts.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
        ?? throw new NotFoundException(Messages.AccountNotFound);
}
