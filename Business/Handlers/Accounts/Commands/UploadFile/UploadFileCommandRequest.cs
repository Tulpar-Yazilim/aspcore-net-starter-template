using MediatR;
using Microsoft.AspNetCore.Http;

namespace Business.Handlers.Accounts.Commands.UploadFile;

public class UploadFileCommandRequest : IRequest<UploadFileCommandResult>
{
    public IFormFile File { get; set; }
}