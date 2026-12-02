namespace Grasp.Application.Common.Abstractions.Realtime;

/// <summary>
/// Рассылка изменений настроек всем открытым сессиям пользователя.
/// Реализация живёт в API-слое (SignalR), приложение о транспорте не знает.
/// </summary>
public interface IAppsOrderNotifier
{
    Task AppsOrderChangedAsync(Guid userId, IReadOnlyList<string> order, CancellationToken cancellationToken);
}
