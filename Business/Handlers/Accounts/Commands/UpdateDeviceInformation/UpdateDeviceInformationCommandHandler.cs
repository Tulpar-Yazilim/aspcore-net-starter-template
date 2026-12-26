using Core.Security;
using DataAccess;
using MediatR;
using System.Threading.Tasks;
using System.Threading;

namespace Business.Handlers.Accounts.Commands.UpdateDeviceInformation;

public class UpdateDeviceInformationCommandHandler(AppDbContext db, CurrentUser user)
    : IRequestHandler<UpdateDeviceInformationCommandRequest>
{
    public async Task Handle(UpdateDeviceInformationCommandRequest request, CancellationToken cancellationToken)
    {
        var account = await db.Accounts.GetOrThrowAsync(user.Id, cancellationToken);
        account.DeviceInformation = request.DeviceInformation;
        await db.SaveChangesAsync(cancellationToken);
    }
}
