using Business.Handlers.Accounts.Commands.ConfirmEmail;
using Core.Constants;
using FluentValidation;

namespace Business.Handlers.Accounts.ValidationRules;

public class ConfirmEmailValidator : AbstractValidator<ConfirmEmailCommandRequest>
{
    public ConfirmEmailValidator()
    {
        RuleFor(m => m.Token).NotEmpty().WithMessage(Messages.TokenEmpty);
    }
}
