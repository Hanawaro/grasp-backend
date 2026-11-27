using Grasp.Domain.Modules.Auth.Roles;

namespace Grasp.Application.Common.Abstractions.Persistence;

public interface IRoleRepository
{
    Task<IReadOnlyList<Role>> ListAsync(CancellationToken cancellationToken);

    Task<Role?> FindByNameAsync(string name, CancellationToken cancellationToken);

    Task<bool> AssignAsync(Guid userId, string roleName, DateTimeOffset now, CancellationToken cancellationToken);
}
