using Core.Constants;
using FluentValidation;
using MimeKit;

namespace Business.Handlers.Accounts.ValidationRules;

public static class RuleBuilderExtensions
{
    public static IRuleBuilderOptions<T, string> Email<T>(this IRuleBuilderInitial<T, string> ruleBuilder) => ruleBuilder
        .Cascade(CascadeMode.Stop)
        .NotEmpty().WithMessage(Messages.EmailEmpty)
        .MaximumLength(250).WithMessage(Messages.EmailInvalid)
        .EmailAddress().WithMessage(Messages.EmailInvalid)
        .Must(x => MailboxAddress.TryParse(x, out var parsed) && parsed.Address == x) // a bare address, nothing else
        .WithMessage(Messages.EmailInvalid);

    public static IRuleBuilder<T, string> Password<T>(this IRuleBuilder<T, string> ruleBuilder, int minimumLength = 8)
    {
        var options = ruleBuilder
            .NotEmpty().WithMessage(Messages.PasswordEmpty)
            .MinimumLength(minimumLength).WithMessage(Messages.PasswordLength)
            .Matches("[A-Z]").WithMessage(Messages.PasswordUppercaseLetter)
            .Matches("[a-z]").WithMessage(Messages.PasswordLowercaseLetter)
            .Matches("[0-9]").WithMessage(Messages.PasswordDigit)
            .Matches("[^a-zA-Z0-9]").WithMessage(Messages.PasswordSpecialCharacter);
        return options;
    }
}