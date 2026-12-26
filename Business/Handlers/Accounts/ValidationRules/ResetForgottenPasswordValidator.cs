using Business.Handlers.Accounts.Commands.ResetForgottenPassword;
using Core.Constants;
using FluentValidation;

namespace Business.Handlers.Accounts.ValidationRules;

public class ResetForgottenPasswordValidator : AbstractValidator<ResetForgottenPasswordCommandRequest>
{
    public ResetForgottenPasswordValidator()
    {
        RuleFor(m => m.Token).NotEmpty().WithMessage(Messages.TokenEmpty);
        RuleFor(m => m.Password).Password();
        RuleFor(m => m.ConfirmPassword)
            .Equal(m => m.Password)
            .WithMessage(Messages.PasswordAndConfirmPasswordNotSame);
    }
}
