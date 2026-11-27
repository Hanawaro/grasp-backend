using Grasp.Application.Common;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Application.Modules.Auth.Security;
using Grasp.Application.Modules.Users.Dtos;
using MapsterMapper;
using MediatR;

namespace Grasp.Application.Modules.Users.Queries;

public sealed record GetUserByIdQuery(Guid UserId) : IRequest<Result<UserDetailsDto>>;

public sealed class GetUserByIdQueryHandler : IRequestHandler<GetUserByIdQuery, Result<UserDetailsDto>>
{
    private readonly IUserRepository _users;
    private readonly IMapper _mapper;

    public GetUserByIdQueryHandler(IUserRepository users, IMapper mapper)
    {
        _users = users;
        _mapper = mapper;
    }

    public async Task<Result<UserDetailsDto>> Handle(GetUserByIdQuery request, CancellationToken cancellationToken)
    {
        var user = await _users.FindByIdAsync(request.UserId, cancellationToken);
        if (user is null)
        {
            return Result<UserDetailsDto>.Failure(AuthErrors.UserNotFound);
        }

        var roles = await _users.GetRolesAsync(user.Id, cancellationToken);
        var permissions = await _users.GetPermissionsAsync(user.Id, cancellationToken);

        var dto = _mapper.Map<UserDetailsDto>(user);
        dto.Roles = roles;
        dto.Permissions = permissions;

        return Result<UserDetailsDto>.Success(dto);
    }
}
