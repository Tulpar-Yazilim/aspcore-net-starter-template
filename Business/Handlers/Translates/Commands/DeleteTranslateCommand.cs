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
public class DeleteTranslateCommand : IRequest
{
    public Guid Id { get; set; }

    public class DeleteTranslateCommandHandler(AppDbContext db, TranslationService translations)
        : IRequestHandler<DeleteTranslateCommand>
    {
        public async Task Handle(DeleteTranslateCommand request, CancellationToken cancellationToken)
        {
            var translate = await db.Translates.FirstOrDefaultAsync(x => x.Id == request.Id, cancellationToken)
                            ?? throw new NotFoundException(Messages.TranslateNotFound);
            db.Translates.Remove(translate);
            await db.SaveChangesAsync(cancellationToken);
            await translations.InvalidateAsync(cancellationToken, translate.Language);
        }
    }
}
