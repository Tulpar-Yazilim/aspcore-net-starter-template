using System.Threading;
using System.Threading.Tasks;
using Business.Helpers;
using MediatR;

namespace Business.Handlers.Notification.Commands.CancelNotification;

public class CancelNotificationCommandHandler(
    IFirebaseNotificationService notificationService)
    : IRequestHandler<CancelNotificationCommandRequest>
{
    public async Task Handle(CancelNotificationCommandRequest request,
        CancellationToken cancellationToken)
    {
        await notificationService.CancelNotification(request.Tokens, request.CollapseId);
    }
}