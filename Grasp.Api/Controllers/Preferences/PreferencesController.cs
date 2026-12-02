using Grasp.Api.Common;
using Grasp.Application.Modules.Preferences.Commands;
using Grasp.Application.Modules.Preferences.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Grasp.Api.Controllers.Preferences;

[ApiController]
[Route("api/v1/preferences")]
[Produces("application/json")]
[Authorize]
[EnableRateLimiting("api")]
public sealed class PreferencesController : ControllerBase
{
    private readonly ISender _sender;

    public PreferencesController(ISender sender)
    {
        _sender = sender;
    }

    [HttpGet("apps-order")]
    [ProducesResponseType(typeof(IReadOnlyList<string>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAppsOrder(CancellationToken cancellationToken)
    {
        var result = await _sender.Send(new GetAppsOrderQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("apps-order")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SaveAppsOrder(
        [FromBody] SaveAppsOrderRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _sender.Send(new SaveAppsOrderCommand(request.Order), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record SaveAppsOrderRequest(IReadOnlyList<string> Order);
