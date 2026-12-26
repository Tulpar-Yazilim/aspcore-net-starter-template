using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Business.Handlers.Accounts.Commands.DeleteProfile;

public class DeleteProfileCommandRequest : IRequest
{
    public string Password { get; set; }
}
