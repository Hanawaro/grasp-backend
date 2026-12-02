namespace Grasp.Application.Common.Abstractions;

public interface IUnitOfWork
{
    bool HasActiveTransaction { get; }

    Task BeginAsync(CancellationToken cancellationToken);

    Task CommitAsync(CancellationToken cancellationToken);

    Task RollbackAsync(CancellationToken cancellationToken);
}

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

public interface ICurrentUser
{
    Guid? UserId { get; }

    /// <summary>Идентификатор текущей сессии (sid из access-токена).</summary>
    Guid? SessionId { get; }

    bool IsAuthenticated { get; }
}

public interface IClientContext
{
    string? IpAddress { get; }

    string? UserAgent { get; }
}
