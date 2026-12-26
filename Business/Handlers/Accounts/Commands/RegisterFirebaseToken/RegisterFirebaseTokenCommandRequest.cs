using MediatR;

namespace Business.Handlers.Accounts.Commands.RegisterFirebaseToken;

public class RegisterFirebaseTokenCommandRequest : IRequest
{
    public string FirebaseToken { get; set; }
}