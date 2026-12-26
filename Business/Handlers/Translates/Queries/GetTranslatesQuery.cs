using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Core.Entities.Dtos;
using Core.Security;
using DataAccess;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Business.Handlers.Translates.Queries;

[RequiresPermission(Permissions.TranslatesManage)]
public class GetTranslatesQuery : IRequest<List<TranslateDto>>
{
    public string LanguageCode { get; set; }

    public class GetTranslatesQueryHandler(AppDbContext db) : IRequestHandler<GetTranslatesQuery, List<TranslateDto>>
    {
        public Task<List<TranslateDto>> Handle(GetTranslatesQuery request, CancellationToken cancellationToken) =>
            db.Translates.Where(x => string.IsNullOrEmpty(request.LanguageCode) || x.Language == request.LanguageCode)
                .OrderBy(x => x.Code)
                .Select(x => new TranslateDto(x.Id, x.Language, x.Code, x.Value))
                .ToListAsync(cancellationToken);
    }
}
