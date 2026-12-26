using Business.Helpers;
using FirebaseAdmin.Messaging;
using Core.Security;
using MediatR;

namespace Business.Handlers.Notification.Commands.SendNotification;

[RequiresPermission(Permissions.NotificationsManage)]
public class SendNotificationCommandRequest: FirebasePushRequest, IRequest<BatchResponse>
{ 
}