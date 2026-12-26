using System.Collections.Generic;
using Core.Security;
using MediatR;

namespace Business.Handlers.Notification.Commands.CancelNotification;

[RequiresPermission(Permissions.NotificationsManage)]
public class CancelNotificationCommandRequest: IRequest
{ 
    public List<string> Tokens { get; set; } = [];
    public string CollapseId { get; set; }
}