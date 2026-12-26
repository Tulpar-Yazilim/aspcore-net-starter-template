using Core.Entities.Concrete;
using MediatR;

namespace Business.Handlers.Accounts.Commands.UpdateDeviceInformation;

public class UpdateDeviceInformationCommandRequest : IRequest
{
    public DeviceInformation DeviceInformation { get; set; }
}