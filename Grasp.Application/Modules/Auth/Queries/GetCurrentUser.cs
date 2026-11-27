using Grasp.Application.Common;
using Grasp.Application.Common.Abstractions;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Application.Modules.Auth.Security;
using Grasp.Application.Modules.Users.Dtos;
using MapsterMapper;
using MediatR;

namespace Grasp.Application.Modules.Auth.Queries;

public sealed record GetCurrentUserQuery : IRequest<Result<UserProfileDto>>;

public sealed class GetCurrentUserQueryHandler : IRequestHandler<GetCurrentUserQuery, Result<UserProfileDto>>
{
    private readonly IUserRepository _users;
    private readonly ICurrentUser _currentUser;
    private readonly IMapper _mapper;

    public GetCurrentUserQueryHandler(IUserRepository users, ICurrentUser currentUser, IMapper mapper)
    {
        _users = users;
        _currentUser = currentUser;
        _mapper = mapper;
    }

    public async Task<Result<UserProfileDto>> Handle(GetCurrentUserQuery request, CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Result<UserProfileDto>.Failure(AuthErrors.NotAuthenticated);
        }

        var user = await _users.FindByIdAsync(userId, cancellationToken);
        if (user is null)
        {
            return Result<UserProfileDto>.Failure(AuthErrors.UserNotFound);
        }

        var roles = await _users.GetRolesAsync(user.Id, cancellationToken);
        var dto = _mapper.Map<UserProfileDto>(user);
        dto.Roles = roles;

        return Result<UserProfileDto>.Success(dto);
    }
}
