using System.Threading;
using System.Threading.Tasks;
using Business.Helpers;
using MediatR;

namespace Business.Handlers.Notification.Commands.GetNotification;

public class GetNotificationCommandHandler(
    IExpoNotificationService notificationService)
    : IRequestHandler<GetNotificationCommandRequest, TicketDeliveryStatus>
{
    
    public async Task<TicketDeliveryStatus> Handle(GetNotificationCommandRequest request, CancellationToken cancellationToken)
    {
        var response = await notificationService.GetNotificationReceiptsAsync(request.TicketId);
        return response;
    }
}