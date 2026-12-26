using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Business.Helpers;
using Core.Constants;
using Core.Entities.Dtos;
using Core.Exceptions;
using DataAccess;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Business.Handlers.Translates.Queries;

/// <summary>Looks a translation up by id, or else by code and language (default: the caller's).</summary>
public class GetTranslateQuery : IRequest<TranslateDto>
{
    public Guid? Id { get; set; }
    public string Code { get; set; }
    public string Language { get; set; }

    public class GetTranslateQueryHandler(AppDbContext db, ILanguageHelper languageHelper)
        : IRequestHandler<GetTranslateQuery, TranslateDto>
    {
        public async Task<TranslateDto> Handle(GetTranslateQuery request, CancellationToken cancellationToken)
        {
            var language = request.Language ?? languageHelper.GetAcceptLanguageWithDefaultRules();
            var translates = request.Id is { } id
                ? db.Translates.Where(x => x.Id == id)
                : db.Translates.Where(x => x.Code == request.Code && x.Language == language);

            return await translates.Select(x => new TranslateDto(x.Id, x.Language, x.Code, x.Value))
                       .FirstOrDefaultAsync(cancellationToken)
                   ?? throw new NotFoundException(Messages.TranslateNotFound);
        }
    }
}
