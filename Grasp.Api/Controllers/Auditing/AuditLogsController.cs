using Grasp.Api.Common;
using Grasp.Api.Security;
using Grasp.Application.Modules.Auditing.Queries;
using Grasp.Application.Common;
using Grasp.Application.Modules.Auth.Security;
using Grasp.Application.Modules.Auditing.Dtos;
using Grasp.Domain.Modules.Auth.Auditing;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Grasp.Api.Controllers.Auditing;

[ApiController]
[Route("api/v1/audit-logs")]
[Produces("application/json")]
[Authorize]
[EnableRateLimiting("api")]
public sealed class AuditLogsController : ControllerBase
{
    private readonly ISender _sender;

    public AuditLogsController(ISender sender)
    {
        _sender = sender;
    }

    [HttpGet]
    [HasPermission(Permissions.AuditRead)]
    [ProducesResponseType(typeof(PagedResult<AuditLogDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] AuditEventType? eventType = null,
        [FromQuery] Guid? userId = null,
        [FromQuery] DateTimeOffset? from = null,
        [FromQuery] DateTimeOffset? to = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        var result = await _sender.Send(
            new ListAuditLogsQuery(page, pageSize, eventType, userId, from, to),
            cancellationToken);

        return result.ToActionResult(this);
    }
}
