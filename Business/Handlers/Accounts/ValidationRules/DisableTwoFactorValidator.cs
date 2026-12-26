using Business.Handlers.Accounts.Commands.DisableTwoFactor;
using Core.Constants;
using FluentValidation;

namespace Business.Handlers.Accounts.ValidationRules;

public class DisableTwoFactorValidator : AbstractValidator<DisableTwoFactorCommandRequest>
{
    public DisableTwoFactorValidator()
    {
        RuleFor(m => m.Password).Password();
        RuleFor(m => m.Code).NotEmpty().WithMessage(Messages.OtpCodeEmpty);
    }
}
