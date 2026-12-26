using System;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Core.Entities.Concrete;
using Core.Security;
using Core.Utilities;
using DataAccess;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Business.Handlers.AuditLogs.Queries;

public record AuditLogDto(Guid Id, DateTime CreatedAt, Guid? ActorId, string Action, string EntityName, Guid EntityId,
    JsonElement Changes, string CorrelationId);

[RequiresPermission(Permissions.AuditLogsRead)]
public class GetAuditLogsQuery : PageRequest, IRequest<PagedResult<AuditLogDto>>
{
    [FromQuery(Name = "entityName")] public string EntityName { get; set; }
    [FromQuery(Name = "entityId")] public Guid? EntityId { get; set; }

    public class GetAuditLogsQueryHandler(AppDbContext db)
        : IRequestHandler<GetAuditLogsQuery, PagedResult<AuditLogDto>>
    {
        public async Task<PagedResult<AuditLogDto>> Handle(GetAuditLogsQuery request,
            CancellationToken cancellationToken)
        {
            IQueryable<AuditLog> logs = db.AuditLogs;
            if (!string.IsNullOrEmpty(request.EntityName)) logs = logs.Where(x => x.EntityName == request.EntityName);
            if (request.EntityId is { } id) logs = logs.Where(x => x.EntityId == id);

            var page = await logs.OrderByDescending(x => x.CreatedAt).ToPagedAsync(request, cancellationToken);
            return page.Map(x => new AuditLogDto(x.Id, x.CreatedAt, x.ActorId, x.Action, x.EntityName, x.EntityId,
                JsonSerializer.Deserialize<JsonElement>(x.Changes), x.CorrelationId));
        }
    }
}
