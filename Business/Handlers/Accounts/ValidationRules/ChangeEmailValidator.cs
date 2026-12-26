using Business.Handlers.Accounts.Commands.ChangeEmail;
using FluentValidation;

namespace Business.Handlers.Accounts.ValidationRules;

public class ChangeEmailValidator : AbstractValidator<ChangeEmailCommandRequest>
{
    public ChangeEmailValidator()
    {
        RuleFor(m => m.Email).Email();
        RuleFor(m => m.Password).Password();
    }
}
