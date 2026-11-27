using Grasp.Application.Common;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Application.Modules.Roles.Dtos;
using MapsterMapper;
using MediatR;

namespace Grasp.Application.Modules.Roles.Queries;

public sealed record ListRolesQuery : IRequest<Result<IReadOnlyList<RoleDto>>>;

public sealed class ListRolesQueryHandler : IRequestHandler<ListRolesQuery, Result<IReadOnlyList<RoleDto>>>
{
    private readonly IRoleRepository _roles;
    private readonly IMapper _mapper;

    public ListRolesQueryHandler(IRoleRepository roles, IMapper mapper)
    {
        _roles = roles;
        _mapper = mapper;
    }

    public async Task<Result<IReadOnlyList<RoleDto>>> Handle(ListRolesQuery request, CancellationToken cancellationToken)
    {
        var roles = await _roles.ListAsync(cancellationToken);
        var dtos = roles.Select(_mapper.Map<RoleDto>).ToArray();

        return Result<IReadOnlyList<RoleDto>>.Success(dtos);
    }
}
