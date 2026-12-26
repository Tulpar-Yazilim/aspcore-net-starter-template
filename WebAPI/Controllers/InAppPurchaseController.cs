using System.Threading;
using System.Threading.Tasks;
using Business.Handlers.InAppPurchase.Apple;
using Business.Handlers.InAppPurchase.Google;
using Business.Helpers;
using Google.Apis.AndroidPublisher.v3.Data;
using Microsoft.AspNetCore.Mvc;

namespace WebAPI.Controllers;

/// <summary>In-app purchase receipts</summary>
public class InAppPurchaseController : BaseApiController
{
    /// <summary>Validate a Google Play receipt</summary>
    [HttpPost("validate-google-receipt")]
    public Task<ProductPurchase> ValidateGoogleReceipt([FromBody] ValidateGoogleReceiptCommandRequest request, CancellationToken cancellationToken) =>
        Mediator.Send(request, cancellationToken);

    /// <summary>Validate an App Store receipt</summary>
    [HttpPost("validate-apple-receipt")]
    public Task<AppleInAppPurchase> ValidateAppleReceipt([FromBody] ValidateAppleReceiptCommandRequest request, CancellationToken cancellationToken) =>
        Mediator.Send(request, cancellationToken);
}
