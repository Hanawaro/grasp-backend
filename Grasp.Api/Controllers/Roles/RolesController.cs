using Grasp.Api.Common;
using Grasp.Api.Security;
using Grasp.Application.Modules.Auth.Security;
using Grasp.Application.Modules.Roles.Dtos;
using Grasp.Application.Modules.Roles.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Grasp.Api.Controllers.Roles;

[ApiController]
[Route("api/v1/roles")]
[Produces("application/json")]
[Authorize]
[EnableRateLimiting("api")]
public sealed class RolesController : ControllerBase
{
    private readonly ISender _sender;

    public RolesController(ISender sender)
    {
        _sender = sender;
    }

    [HttpGet]
    [HasPermission(Permissions.RolesRead)]
    [ProducesResponseType(typeof(IReadOnlyList<RoleDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var result = await _sender.Send(new ListRolesQuery(), cancellationToken);
        return result.ToActionResult(this);
    }
}
