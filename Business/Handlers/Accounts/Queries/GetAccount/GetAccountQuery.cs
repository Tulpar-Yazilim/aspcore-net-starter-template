using System;
using System.Threading;
using System.Threading.Tasks;
using Core.Entities.Dtos.Account;
using Core.Security;
using DataAccess;
using Mapster;
using MediatR;

namespace Business.Handlers.Accounts.Queries.GetAccount;

[AdminOnly]
public class GetAccountQuery : IRequest<AccountDetailDto>
{
    public Guid AccountId { get; set; }

    public class GetAccountQueryHandler(AppDbContext db) : IRequestHandler<GetAccountQuery, AccountDetailDto>
    {
        public async Task<AccountDetailDto> Handle(GetAccountQuery request, CancellationToken cancellationToken) =>
            (await db.Accounts.GetOrThrowAsync(request.AccountId, cancellationToken)).Adapt<AccountDetailDto>();
    }
}
