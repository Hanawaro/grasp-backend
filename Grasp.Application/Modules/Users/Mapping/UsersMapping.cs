using Grasp.Application.Modules.Users.Dtos;
using Grasp.Domain.Modules.Auth.Users;
using Mapster;

namespace Grasp.Application.Modules.Users.Mapping;

public static class UsersMapping
{
    public static void Register(TypeAdapterConfig config)
    {
        config.NewConfig<User, UserProfileDto>()
            .Map(dest => dest.Status, src => src.Status.ToString())
            .Map(dest => dest.EmailConfirmed, src => src.IsEmailConfirmed)
            .Ignore(dest => dest.Roles);

        config.NewConfig<User, UserDetailsDto>()
            .Map(dest => dest.Status, src => src.Status.ToString())
            .Map(dest => dest.EmailConfirmed, src => src.IsEmailConfirmed)
            .Ignore(dest => dest.Roles)
            .Ignore(dest => dest.Permissions);

        config.NewConfig<User, UserListItemDto>()
            .Map(dest => dest.Status, src => src.Status.ToString())
            .Map(dest => dest.EmailConfirmed, src => src.IsEmailConfirmed);
    }
}
