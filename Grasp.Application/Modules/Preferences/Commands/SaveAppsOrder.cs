using FluentValidation;
using Grasp.Application.Common;
using Grasp.Application.Common.Abstractions;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Application.Common.Abstractions.Realtime;
using Grasp.Application.Modules.Auth.Security;
using MediatR;

namespace Grasp.Application.Modules.Preferences.Commands;

/// <summary>
/// Порядок карточек на экране приложений. Идентификаторы — стабильные ключи
/// каталога (goals, reminders, ...), поэтому строка ограничена форматом.
/// </summary>
public sealed record SaveAppsOrderCommand(IReadOnlyList<string> Order) : IRequest<Result>, ITransactionalRequest;

public sealed class SaveAppsOrderCommandValidator : AbstractValidator<SaveAppsOrderCommand>
{
    private const int MaxItems = 100;

    public SaveAppsOrderCommandValidator()
    {
        RuleFor(x => x.Order)
            .NotNull()
            .Must(order => order.Count <= MaxItems)
            .WithMessage($"В порядке не может быть больше {MaxItems} приложений.");

        RuleFor(x => x.Order)
            .Must(order => order.Distinct(StringComparer.Ordinal).Count() == order.Count)
            .WithMessage("Идентификаторы приложений не должны повторяться.");

        RuleForEach(x => x.Order)
            .Matches("^[a-z][a-z0-9_-]{0,31}$")
            .WithMessage("Некорректный идентификатор приложения.");
    }
}

public sealed class SaveAppsOrderCommandHandler : IRequestHandler<SaveAppsOrderCommand, Result>
{
    private readonly IUserPreferencesRepository _preferences;
    private readonly IAppsOrderNotifier _notifier;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;

    public SaveAppsOrderCommandHandler(
        IUserPreferencesRepository preferences,
        IAppsOrderNotifier notifier,
        ICurrentUser currentUser,
        IClock clock)
    {
        _preferences = preferences;
        _notifier = notifier;
        _currentUser = currentUser;
        _clock = clock;
    }

    public async Task<Result> Handle(SaveAppsOrderCommand request, CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Result.Failure(AuthErrors.NotAuthenticated);
        }

        await _preferences.SaveAppsOrderAsync(userId, request.Order, _clock.UtcNow, cancellationToken);

        /* Другие устройства пользователя узнают о новом порядке сразу */
        await _notifier.AppsOrderChangedAsync(userId, request.Order, cancellationToken);

        return Result.Success();
    }
}
