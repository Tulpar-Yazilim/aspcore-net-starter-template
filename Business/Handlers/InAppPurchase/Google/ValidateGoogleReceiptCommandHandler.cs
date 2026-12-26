using System;
using System.Threading;
using System.Threading.Tasks;
using Business.Helpers;
using Core.Constants;
using Core.Enums;
using FluentValidation;
using Google.Apis.AndroidPublisher.v3.Data;
using Microsoft.EntityFrameworkCore;
using DataAccess;
using Core.Exceptions;
using MediatR;


namespace Business.Handlers.InAppPurchase.Google;

public class ValidateGoogleReceiptCommandRequest : IRequest<ProductPurchase>
{
    public string PackageName { get; set; }
    public string ProductId { get; set; }
    public string PurchaseToken { get; set; }
    public string Username { get; set; }
    public string DeviceId { get; set; }
}

public class ValidateGoogleReceiptValidator : AbstractValidator<ValidateGoogleReceiptCommandRequest>
{
    public ValidateGoogleReceiptValidator()
    {
        RuleFor(m => m.PackageName).NotEmpty().WithMessage(Messages.PackageNameEmpty);
        RuleFor(m => m.ProductId).NotEmpty().WithMessage(Messages.ProductIdEmpty);
        RuleFor(m => m.PurchaseToken).NotEmpty().WithMessage(Messages.PurchaseTokenEmpty);
        RuleFor(m => m.Username).NotEmpty().WithMessage(Messages.UsernameEmpty);
        RuleFor(m => m.DeviceId).NotEmpty().WithMessage(Messages.DeviceIdEmpty);
    }
}

public class ValidateGoogleReceiptCommandHandler(
    IGooglePlayValidator googlePlayValidator,
    AppDbContext db)
    : IRequestHandler<ValidateGoogleReceiptCommandRequest, ProductPurchase>
{
    public async Task<ProductPurchase> Handle(ValidateGoogleReceiptCommandRequest request, CancellationToken cancellationToken)
    {
        if (!await db.Accounts.AnyAsync(x =>
                x.Username == request.Username && x.AccountStatus == AccountStatus.Active, cancellationToken))
            throw new NotFoundException(Messages.AccountNotFound);

        var result = await googlePlayValidator.ValidatePurchaseAsync(
            request.PackageName,
            request.ProductId,
            request.PurchaseToken
        );

        if (result == null)
            throw new BadRequestException(Messages.ReceiptValidationFailed);

        return result;
    }
}