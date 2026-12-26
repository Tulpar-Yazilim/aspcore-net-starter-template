using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Core.Entities.Concrete;
using Core.Entities.Dtos.Account;
using Core.Enums;
using Core.Security;
using Core.Utilities;
using DataAccess;
using Mapster;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Business.Handlers.Accounts.Queries.GetAccounts;

[AdminOnly]
public class GetAccountsQuery : PageRequest, IRequest<PagedResult<AccountDto>>
{
    [FromQuery(Name = "status")] public AccountStatus? Status { get; set; }
    [FromQuery(Name = "accountType")] public AccountType? AccountType { get; set; }
    [FromQuery(Name = "query")] public string Query { get; set; }
    [FromQuery(Name = "startDate")] public DateTime? StartDate { get; set; }
    [FromQuery(Name = "endDate")] public DateTime? EndDate { get; set; }

    public class GetAccountsQueryHandler(AppDbContext db) : IRequestHandler<GetAccountsQuery, PagedResult<AccountDto>>
    {
        public async Task<PagedResult<AccountDto>> Handle(GetAccountsQuery request,
            CancellationToken cancellationToken)
        {
            IQueryable<Account> accounts = db.Accounts;
            if (!string.IsNullOrWhiteSpace(request.Query))
            {
                var text = request.Query.Trim();
                accounts = accounts.Where(x => x.Username.Contains(text)); // citext: ignores case
            }

            if (request.StartDate is { } start)
            {
                var from = DateTime.SpecifyKind(start.Date, DateTimeKind.Utc);
                accounts = accounts.Where(x => x.CreatedAt >= from);
            }

            if (request.EndDate is { } end)
            {
                var before = DateTime.SpecifyKind(end.Date.AddDays(1), DateTimeKind.Utc);
                accounts = accounts.Where(x => x.CreatedAt < before);
            }

            if (request.AccountType is { } type) accounts = accounts.Where(x => x.AccountType == type);
            if (request.Status is { } status) accounts = accounts.Where(x => x.AccountStatus == status);

            var page = await accounts.OrderByDescending(x => x.CreatedAt).ToPagedAsync(request, cancellationToken);
            return page.Map(x => x.Adapt<AccountDto>());
        }
    }
}
