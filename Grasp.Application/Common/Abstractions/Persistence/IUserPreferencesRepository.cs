namespace Grasp.Application.Common.Abstractions.Persistence;

/// <summary>
/// Пользовательские настройки, которые должны переживать смену устройства:
/// сейчас это порядок карточек на экране приложений.
/// </summary>
public interface IUserPreferencesRepository
{
    /// <summary>Сохранённый порядок приложений; пустой список, если пользователь ещё не менял порядок.</summary>
    Task<IReadOnlyList<string>> GetAppsOrderAsync(Guid userId, CancellationToken cancellationToken);

    Task SaveAppsOrderAsync(
        Guid userId,
        IReadOnlyList<string> appsOrder,
        DateTimeOffset updatedAt,
        CancellationToken cancellationToken);
}
