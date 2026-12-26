using Business.Helpers;
using FirebaseAdmin.Messaging;
using MediatR;

namespace Business.Handlers.Notification.Commands.SendNotification;

public class SendNotificationCommandRequest: FirebasePushRequest, IRequest<BatchResponse>
{ 
}