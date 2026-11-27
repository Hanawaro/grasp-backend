using Grasp.Application.Common;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Application.Modules.Users.Dtos;
using MapsterMapper;
using MediatR;

namespace Grasp.Application.Modules.Users.Queries;

public sealed record ListUsersQuery(int Page, int PageSize, string? Search) : IRequest<Result<PagedResult<UserListItemDto>>>;

public sealed class ListUsersQueryHandler : IRequestHandler<ListUsersQuery, Result<PagedResult<UserListItemDto>>>
{
    private readonly IUserRepository _users;
    private readonly IMapper _mapper;

    public ListUsersQueryHandler(IUserRepository users, IMapper mapper)
    {
        _users = users;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<UserListItemDto>>> Handle(ListUsersQuery request, CancellationToken cancellationToken)
    {
        var page = new PageQuery(request.Page, request.PageSize);
        var search = string.IsNullOrWhiteSpace(request.Search)
            ? null
            : request.Search.Trim().ToUpperInvariant();

        var (items, total) = await _users.ListAsync(page.Skip, page.NormalizedPageSize, search, cancellationToken);
        var dtos = items.Select(_mapper.Map<UserListItemDto>).ToArray();

        return Result<PagedResult<UserListItemDto>>.Success(
            new PagedResult<UserListItemDto>(dtos, page.NormalizedPage, page.NormalizedPageSize, total));
    }
}
