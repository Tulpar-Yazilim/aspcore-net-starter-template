using Business.Handlers.Accounts.Commands.ForgotPassword;
using FluentValidation;

namespace Business.Handlers.Accounts.ValidationRules;

public class ForgotPasswordValidator : AbstractValidator<ForgotPasswordCommandRequest>
{
    public ForgotPasswordValidator()
    {
        RuleFor(m => m.Email).Email();
    }
}
