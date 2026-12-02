using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Grasp.Api.Controllers.Health;

/// <summary>
/// Лёгкая проверка доступности API для клиента: отвечает без авторизации,
/// чтобы приложение не сыпало 401 в консоли при проверке связи.
/// Детальные проверки состояния (/health/live, /health/ready) остаются
/// служебными и не проксируются на клиент.
/// </summary>
[ApiController]
[Route("api/v1/health")]
[AllowAnonymous]
public sealed class HealthController : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult Get()
    {
        return NoContent();
    }
}
