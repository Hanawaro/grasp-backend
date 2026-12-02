using Grasp.Api.Realtime;
using Grasp.Application.Common.Abstractions.Realtime;
using Microsoft.AspNetCore.SignalR;

namespace Grasp.Api.Realtime;

internal sealed class AppsOrderNotifier : IAppsOrderNotifier
{
    private readonly IHubContext<SyncHub> _hub;

    public AppsOrderNotifier(IHubContext<SyncHub> hub)
    {
        _hub = hub;
    }

    public Task AppsOrderChangedAsync(Guid userId, IReadOnlyList<string> order, CancellationToken cancellationToken)
    {
        return _hub.Clients
            .Group(SyncGroups.User(userId))
            .SendAsync("appsOrderChanged", order, cancellationToken);
    }
}

/// <summary>
/// SignalR по умолчанию ищет ClaimTypes.NameIdentifier, а токены Grasp хранят
/// идентификатор в стандартном claim "sub" (MapInboundClaims = false).
/// </summary>
internal sealed class SubUserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection)
    {
        return connection.User?.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)?.Value;
    }
}
