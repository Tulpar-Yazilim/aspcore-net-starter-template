using Business.Handlers.Accounts.Commands.SetPermissions;
using Core.Constants;
using Core.Security;
using FluentValidation;

namespace Business.Handlers.Accounts.ValidationRules;

public class SetPermissionsValidator : AbstractValidator<SetPermissionsCommandRequest>
{
    public SetPermissionsValidator()
    {
        RuleFor(m => m.AccountId).NotEmpty().WithMessage(Messages.AccountEmpty);
        RuleFor(m => m.Permissions).NotNull().WithMessage(Messages.PermissionUnknown);
        RuleForEach(m => m.Permissions).Must(p => p != null && Permissions.All.Contains(p))
            .WithMessage(Messages.PermissionUnknown);
    }
}
