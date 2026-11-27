using Grasp.Application.Modules.Roles.Dtos;
using Grasp.Domain.Modules.Auth.Roles;
using Mapster;

namespace Grasp.Application.Modules.Roles.Mapping;

public static class RolesMapping
{
    public static void Register(TypeAdapterConfig config)
    {
        config.NewConfig<Role, RoleDto>()
            .Map(dest => dest.Permissions, src => (IReadOnlyList<string>)src.Permissions);
    }
}
