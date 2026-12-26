using System;
using System.Threading;
using System.Threading.Tasks;
using Business.Helpers;
using Core.Constants;
using Core.Entities.Concrete;
using Core.Exceptions;
using Core.Security;
using DataAccess;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Business.Handlers.Translates.Commands;

/// <summary>Returns the id of the new translation.</summary>
[RequiresPermission(Permissions.TranslatesManage)]
public class CreateTranslateCommand : IRequest<Guid>
{
    public string LanguageCode { get; set; }
    public string Value { get; set; }
    public string Code { get; set; }

    public class CreateTranslateCommandHandler(AppDbContext db, TranslationService translations)
        : IRequestHandler<CreateTranslateCommand, Guid>
    {
        public async Task<Guid> Handle(CreateTranslateCommand request, CancellationToken cancellationToken)
        {
            if (await db.Translates.AnyAsync(x => x.Language == request.LanguageCode && x.Code == request.Code,
                    cancellationToken))
                throw new ConflictException(Messages.NameAlreadyExist);

            var translate = new Translate
            {
                Language = request.LanguageCode,
                Value = request.Value,
                Code = request.Code
            };
            db.Translates.Add(translate);
            await db.SaveChangesAsync(cancellationToken);
            await translations.InvalidateAsync(cancellationToken, translate.Language);
            return translate.Id;
        }
    }
}
