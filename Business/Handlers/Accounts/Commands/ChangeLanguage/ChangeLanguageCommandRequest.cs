using MediatR;

namespace Business.Handlers.Accounts.Commands.ChangeLanguage;

public class ChangeLanguageCommandRequest : IRequest
{
    public string Language { get; set; }
}