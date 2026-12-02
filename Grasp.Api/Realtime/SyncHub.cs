using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Grasp.Api.Realtime;

/// <summary>
/// Каналы изменений. Группа на пользователя: одно и то же изменение получают
/// все его открытые устройства — браузер на компьютере, PWA на телефоне и т.д.
/// </summary>
[Authorize]
public sealed class SyncHub : Hub
{
    public override async Task OnConnectedAsync()
    {
        if (Guid.TryParse(Context.UserIdentifier, out var userId))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, SyncGroups.User(userId));
        }

        await base.OnConnectedAsync();
    }
}

public static class SyncGroups
{
    public static string User(Guid userId) => $"user:{userId:N}";
}
