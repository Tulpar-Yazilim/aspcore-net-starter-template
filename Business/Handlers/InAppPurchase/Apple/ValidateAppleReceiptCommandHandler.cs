using System;
using System.Threading;
using System.Threading.Tasks;
using Business.Helpers;
using Core.Constants;
using Core.Enums;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using DataAccess;
using Core.Exceptions;
using MediatR;


namespace Business.Handlers.InAppPurchase.Apple;

public class ValidateAppleReceiptCommandRequest : IRequest<AppleInAppPurchase>
{
    public string ReceiptData { get; set; }
    public string Username { get; set; }
    public string DeviceId { get; set; }
}

public class ValidateAppleReceiptValidator : AbstractValidator<ValidateAppleReceiptCommandRequest>
{
    public ValidateAppleReceiptValidator()
    {
        RuleFor(m => m.ReceiptData).NotEmpty().WithMessage(Messages.ReceiptDataEmpty);
        RuleFor(m => m.Username).NotEmpty().WithMessage(Messages.UsernameEmpty);
        RuleFor(m => m.DeviceId).NotEmpty().WithMessage(Messages.DeviceIdEmpty);
    }
}

public class ValidateAppleReceiptCommandHandler(
    IApplePurchaseValidator applePurchaseValidator,
    AppDbContext db)
    : IRequestHandler<ValidateAppleReceiptCommandRequest, AppleInAppPurchase>
{
    public async Task<AppleInAppPurchase> Handle(ValidateAppleReceiptCommandRequest request, CancellationToken cancellationToken)
    {
        if (!await db.Accounts.AnyAsync(x =>
                x.Username == request.Username && x.AccountStatus == AccountStatus.Active, cancellationToken))
            throw new NotFoundException(Messages.AccountNotFound);

        var result = await applePurchaseValidator.ValidateAsync(request.ReceiptData, cancellationToken);
        if (result == null)
            throw new BadRequestException(Messages.ReceiptValidationFailed);

        return result;
    }
}