using System.Threading;
using System.Threading.Tasks;
using Business.Handlers.AuditLogs.Queries;
using Core.Utilities;
using Microsoft.AspNetCore.Mvc;

namespace WebAPI.Controllers;

/// <summary>Audit log: who changed what (permission audit-logs.read)</summary>
public class LogsController : BaseApiController
{
    /// <summary>List changes, newest first</summary>
    [HttpGet]
    public Task<PagedResult<AuditLogDto>> GetList([FromQuery] GetAuditLogsQuery query, CancellationToken cancellationToken) =>
        Mediator.Send(query, cancellationToken);
}
