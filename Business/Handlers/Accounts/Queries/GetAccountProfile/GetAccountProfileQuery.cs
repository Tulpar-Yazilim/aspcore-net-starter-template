using System.Threading;
using System.Threading.Tasks;
using Business.Helpers;
using Core.Entities.Dtos.Account;
using Core.Security;
using DataAccess;
using Mapster;
using MediatR;

namespace Business.Handlers.Accounts.Queries.GetAccountProfile;

public class GetAccountProfileQuery : IRequest<AccountProfileDto>
{
    public class GetAccountProfileQueryHandler(AppDbContext db, CurrentUser user, MediaUrls media)
        : IRequestHandler<GetAccountProfileQuery, AccountProfileDto>
    {
        public async Task<AccountProfileDto> Handle(GetAccountProfileQuery request,
            CancellationToken cancellationToken)
        {
            var account = await db.Accounts.GetOrThrowAsync(user.Id, cancellationToken);
            var profile = account.Adapt<AccountProfileDto>();
            profile.PhotoUrl = media.For(account.PhotoUrl);
            return profile;
        }
    }
}
