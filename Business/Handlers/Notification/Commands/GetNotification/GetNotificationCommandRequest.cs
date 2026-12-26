using Business.Helpers;
using MediatR;

namespace Business.Handlers.Notification.Commands.GetNotification;

public class GetNotificationCommandRequest : IRequest<TicketDeliveryStatus>
{
    public string TicketId { get; set; }
}