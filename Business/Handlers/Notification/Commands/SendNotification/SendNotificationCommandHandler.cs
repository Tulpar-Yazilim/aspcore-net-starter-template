using System.Threading;
using System.Threading.Tasks;
using Business.Handlers.Notification.ValidationRules;
using Business.Helpers;
using FirebaseAdmin.Messaging;
using MediatR;

namespace Business.Handlers.Notification.Commands.SendNotification;

public class SendNotificationCommandHandler(
    IFirebaseNotificationService notificationService)
    : IRequestHandler<SendNotificationCommandRequest, BatchResponse>
{
    public async Task<BatchResponse> Handle(SendNotificationCommandRequest request,
        CancellationToken cancellationToken)
    {
        var response = await notificationService.SendNotificationAsync(request);
        return response;
    }
}