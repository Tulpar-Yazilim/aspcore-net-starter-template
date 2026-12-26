using System.Threading;
using System.Threading.Tasks;
using Business.Helpers;
using Core.Constants;
using FluentValidation;
using Google.Apis.AndroidPublisher.v3.Data;
using Core.Exceptions;
using MediatR;


namespace Business.Handlers.InAppPurchase.Google;

public class ValidateGoogleReceiptCommandRequest : IRequest<ProductPurchase>
{
    public string PackageName { get; set; }
    public string ProductId { get; set; }
    public string PurchaseToken { get; set; }
    public string DeviceId { get; set; }
}

public class ValidateGoogleReceiptValidator : AbstractValidator<ValidateGoogleReceiptCommandRequest>
{
    public ValidateGoogleReceiptValidator()
    {
        RuleFor(m => m.PackageName).NotEmpty().WithMessage(Messages.PackageNameEmpty);
        RuleFor(m => m.ProductId).NotEmpty().WithMessage(Messages.ProductIdEmpty);
        RuleFor(m => m.PurchaseToken).NotEmpty().WithMessage(Messages.PurchaseTokenEmpty);
        RuleFor(m => m.DeviceId).NotEmpty().WithMessage(Messages.DeviceIdEmpty);
    }
}

public class ValidateGoogleReceiptCommandHandler(IGooglePlayValidator googlePlayValidator)
    : IRequestHandler<ValidateGoogleReceiptCommandRequest, ProductPurchase>
{
    public async Task<ProductPurchase> Handle(ValidateGoogleReceiptCommandRequest request, CancellationToken cancellationToken)
    {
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