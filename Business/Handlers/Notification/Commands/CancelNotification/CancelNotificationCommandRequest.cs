using System.Collections.Generic;
using MediatR;

namespace Business.Handlers.Notification.Commands.CancelNotification;

public class CancelNotificationCommandRequest: IRequest
{ 
    public List<string> Tokens { get; set; } = [];
    public string CollapseId { get; set; }
}