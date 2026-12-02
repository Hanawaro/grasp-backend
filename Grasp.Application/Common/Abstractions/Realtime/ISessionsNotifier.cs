namespace Grasp.Application.Common.Abstractions.Realtime;

/// <summary>
/// Сообщает открытым сессиям пользователя, что список устройств изменился
/// (новый вход, выход, закрытие сессии), чтобы настройки обновились сами.
/// </summary>
public interface ISessionsNotifier
{
    Task SessionsChangedAsync(Guid userId, CancellationToken cancellationToken);
}
