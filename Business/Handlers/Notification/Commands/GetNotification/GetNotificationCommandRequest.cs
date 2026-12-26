using Business.Helpers;
using Core.Security;
using MediatR;

namespace Business.Handlers.Notification.Commands.GetNotification;

[RequiresPermission(Permissions.NotificationsManage)]
public class GetNotificationCommandRequest : IRequest<TicketDeliveryStatus>
{
    public string TicketId { get; set; }
}