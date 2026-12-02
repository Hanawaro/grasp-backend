using Grasp.Application.Common;
using Grasp.Application.Common.Abstractions;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Application.Modules.Auth.Security;
using MediatR;

namespace Grasp.Application.Modules.Preferences.Queries;

public sealed record GetAppsOrderQuery : IRequest<Result<IReadOnlyList<string>>>;

public sealed class GetAppsOrderQueryHandler : IRequestHandler<GetAppsOrderQuery, Result<IReadOnlyList<string>>>
{
    private readonly IUserPreferencesRepository _preferences;
    private readonly ICurrentUser _currentUser;

    public GetAppsOrderQueryHandler(IUserPreferencesRepository preferences, ICurrentUser currentUser)
    {
        _preferences = preferences;
        _currentUser = currentUser;
    }

    public async Task<Result<IReadOnlyList<string>>> Handle(
        GetAppsOrderQuery request,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Result<IReadOnlyList<string>>.Failure(AuthErrors.NotAuthenticated);
        }

        var order = await _preferences.GetAppsOrderAsync(userId, cancellationToken);
        return Result<IReadOnlyList<string>>.Success(order);
    }
}
