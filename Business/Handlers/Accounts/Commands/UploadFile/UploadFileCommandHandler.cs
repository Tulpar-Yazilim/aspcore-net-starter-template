using Business.Helpers;
using MediatR;
using System.IO;
using System.Threading.Tasks;
using System.Threading;
using System;

namespace Business.Handlers.Accounts.Commands.UploadFile;

public class UploadFileCommandHandler(MediaUrls media)
    : IRequestHandler<UploadFileCommandRequest, UploadFileCommandResult>
{
    public async Task<UploadFileCommandResult> Handle(UploadFileCommandRequest request, CancellationToken cancellationToken)
    {
        var file = request.File;
        Directory.CreateDirectory(media.Folder);

        var fileName = $"{Guid.CreateVersion7()}{Path.GetExtension(file.FileName).ToLowerInvariant()}";
        await using var target = new FileStream(Path.Combine(media.Folder, fileName), FileMode.CreateNew);
        await file.CopyToAsync(target, cancellationToken);

        return new UploadFileCommandResult
        {
            ContentType = file.ContentType,
            ContentLength = file.Length,
            FileName = fileName,
            FileUrl = media.For(fileName)
        };
    }
}
