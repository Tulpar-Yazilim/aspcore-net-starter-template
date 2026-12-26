using System.Linq;
using Business.Handlers.Accounts.Commands.ChangeLanguage;
using Core.Constants;
using FluentValidation;

namespace Business.Handlers.Accounts.ValidationRules;

public class ChangeLanguageValidator : AbstractValidator<ChangeLanguageCommandRequest>
{
    private readonly string[] _allowedLanguages =
    [
        "en",
        "tr",
        "de",
        "es",
        "fr",
        "nl"
    ];

    public ChangeLanguageValidator()
    {
        RuleFor(x => x.Language)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage(Messages.LanguageCodeEmpty)
            .Must(lang => _allowedLanguages.Contains(lang.ToLower()))
            .WithMessage(Messages.LanguageNotFound);
    }
}