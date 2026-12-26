using MediatR;
using Microsoft.AspNetCore.Http;

namespace Business.Handlers.Accounts.Commands.UploadProfilePicture;

public class UploadProfilePictureCommandRequest : IRequest<string>
{
    public IFormFile File { get; set; }
}