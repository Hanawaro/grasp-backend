using Grasp.Domain.Modules.Auth.Users;

namespace Grasp.Application.Common.Abstractions.Persistence;

public sealed record FailedLoginState(int FailedAttempts, DateTimeOffset? LockoutEnd);

public interface IUserRepository
{
    Task<User?> FindByIdAsync(Guid userId, CancellationToken cancellationToken);

    Task<User?> FindByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken);

    /// <summary>Вставка с защитой от гонки: false, если normalized_email уже занят.</summary>
    Task<bool> TryInsertAsync(User user, CancellationToken cancellationToken);

    Task<FailedLoginState> RegisterFailedLoginAsync(
        Guid userId,
        int maxFailedAttempts,
        DateTimeOffset lockoutEnd,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    Task RecordSuccessfulLoginAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken);

    Task<bool> ChangePasswordAsync(
        Guid userId,
        string passwordHash,
        Guid securityStamp,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    Task<bool> ConfirmEmailAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken);

    Task<bool> UpdateStatusAsync(
        Guid userId,
        UserStatus status,
        Guid securityStamp,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    Task<bool> RotateSecurityStampAsync(Guid userId, Guid securityStamp, DateTimeOffset now, CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> GetRolesAsync(Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> GetPermissionsAsync(Guid userId, CancellationToken cancellationToken);

    Task<(IReadOnlyList<User> Items, int Total)> ListAsync(
        int skip,
        int take,
        string? search,
        CancellationToken cancellationToken);
}
