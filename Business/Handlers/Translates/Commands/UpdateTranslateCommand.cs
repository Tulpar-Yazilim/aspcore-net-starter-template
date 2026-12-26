using System;
using System.Threading;
using System.Threading.Tasks;
using Business.Helpers;
using Core.Constants;
using Core.Exceptions;
using Core.Security;
using DataAccess;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Business.Handlers.Translates.Commands;

[RequiresPermission(Permissions.TranslatesManage)]
public class UpdateTranslateCommand : IRequest
{
    public Guid Id { get; set; }
    public string LanguageCode { get; set; }
    public string Value { get; set; }
    public string Code { get; set; }

    public class UpdateTranslateCommandHandler(AppDbContext db, TranslationService translations)
        : IRequestHandler<UpdateTranslateCommand>
    {
        public async Task Handle(UpdateTranslateCommand request, CancellationToken cancellationToken)
        {
            var translate = await db.Translates.FirstOrDefaultAsync(x => x.Id == request.Id, cancellationToken)
                            ?? throw new NotFoundException(Messages.TranslateNotFound);
            var oldLanguage = translate.Language;

            translate.Language = request.LanguageCode;
            translate.Value = request.Value;
            translate.Code = request.Code;
            await db.SaveChangesAsync(cancellationToken);
            await translations.InvalidateAsync(cancellationToken, oldLanguage, translate.Language);
        }
    }
}
