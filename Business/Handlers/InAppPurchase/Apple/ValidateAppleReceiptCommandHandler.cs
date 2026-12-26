using System.Threading;
using System.Threading.Tasks;
using Business.Helpers;
using Core.Constants;
using FluentValidation;
using Core.Exceptions;
using MediatR;


namespace Business.Handlers.InAppPurchase.Apple;

public class ValidateAppleReceiptCommandRequest : IRequest<AppleInAppPurchase>
{
    public string ReceiptData { get; set; }
    public string DeviceId { get; set; }
}

public class ValidateAppleReceiptValidator : AbstractValidator<ValidateAppleReceiptCommandRequest>
{
    public ValidateAppleReceiptValidator()
    {
        RuleFor(m => m.ReceiptData).NotEmpty().WithMessage(Messages.ReceiptDataEmpty);
        RuleFor(m => m.DeviceId).NotEmpty().WithMessage(Messages.DeviceIdEmpty);
    }
}

public class ValidateAppleReceiptCommandHandler(IApplePurchaseValidator applePurchaseValidator)
    : IRequestHandler<ValidateAppleReceiptCommandRequest, AppleInAppPurchase>
{
    public async Task<AppleInAppPurchase> Handle(ValidateAppleReceiptCommandRequest request, CancellationToken cancellationToken)
    {
        var result = await applePurchaseValidator.ValidateAsync(request.ReceiptData, cancellationToken);
        if (result == null)
            throw new BadRequestException(Messages.ReceiptValidationFailed);

        return result;
    }
}