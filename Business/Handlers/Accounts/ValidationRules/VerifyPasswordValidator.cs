using Business.Handlers.Accounts.Commands.VerifyPassword;
using FluentValidation;

namespace Business.Handlers.Accounts.ValidationRules;

public class VerifyPasswordValidator : AbstractValidator<VerifyPasswordCommandRequest>
{
    public VerifyPasswordValidator()
    {
        RuleFor(m => m.Password).Password();
    }
}