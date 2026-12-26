using Business.Handlers.Accounts.Commands.UploadFile;
using Business.Helpers;
using Core.Security;
using DataAccess;
using MediatR;
using System.Threading.Tasks;
using System.Threading;

namespace Business.Handlers.Accounts.Commands.UploadProfilePicture;

public class UploadProfilePictureCommandHandler(AppDbContext db, CurrentUser user, IMediator mediator, MediaUrls media)
    : IRequestHandler<UploadProfilePictureCommandRequest, string>
{
    public async Task<string> Handle(UploadProfilePictureCommandRequest request, CancellationToken cancellationToken)
    {
        var account = await db.Accounts.GetOrThrowAsync(user.Id, cancellationToken);
        var upload = await mediator.Send(new UploadFileCommandRequest { File = request.File }, cancellationToken);
        account.PhotoUrl = upload.FileName;
        await db.SaveChangesAsync(cancellationToken);
        return media.For(account.PhotoUrl);
    }
}
