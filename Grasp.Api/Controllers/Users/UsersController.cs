using Grasp.Api.Common;
using Grasp.Api.Contracts;
using Grasp.Api.Security;
using Grasp.Application.Modules.Auth.Queries;
using Grasp.Application.Common;
using Grasp.Application.Modules.Auth.Security;
using Grasp.Application.Modules.Users.Dtos;
using Grasp.Application.Modules.Users.Commands;
using Grasp.Application.Modules.Users.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Grasp.Api.Controllers.Users;

[ApiController]
[Route("api/v1/users")]
[Produces("application/json")]
[Authorize]
[EnableRateLimiting("api")]
public sealed class UsersController : ControllerBase
{
    private readonly ISender _sender;

    public UsersController(ISender sender)
    {
        _sender = sender;
    }

    [HttpGet("me")]
    [ProducesResponseType(typeof(UserProfileDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Me(CancellationToken cancellationToken)
    {
        var result = await _sender.Send(new GetCurrentUserQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet]
    [HasPermission(Permissions.UsersRead)]
    [ProducesResponseType(typeof(PagedResult<UserListItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        CancellationToken cancellationToken = default)
    {
        var result = await _sender.Send(new ListUsersQuery(page, pageSize, search), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    [HasPermission(Permissions.UsersRead)]
    [ProducesResponseType(typeof(UserDetailsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await _sender.Send(new GetUserByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/roles")]
    [HasPermission(Permissions.UsersManageRoles)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AssignRole(Guid id, [FromBody] AssignRoleRequest request, CancellationToken cancellationToken)
    {
        var result = await _sender.Send(new AssignRoleCommand(id, request.RoleName), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/status")]
    [HasPermission(Permissions.UsersManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> SetStatus(Guid id, [FromBody] SetUserStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await _sender.Send(new SetUserStatusCommand(id, request.Status), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpDelete("{id:guid}/sessions")]
    [HasPermission(Permissions.SessionsRevoke)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RevokeSessions(Guid id, CancellationToken cancellationToken)
    {
        var result = await _sender.Send(new RevokeUserSessionsCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
