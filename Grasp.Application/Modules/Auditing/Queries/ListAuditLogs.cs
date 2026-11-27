using Grasp.Application.Common;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Application.Modules.Auditing.Dtos;
using Grasp.Domain.Modules.Auth.Auditing;
using MapsterMapper;
using MediatR;

namespace Grasp.Application.Modules.Auditing.Queries;

public sealed record ListAuditLogsQuery(
    int Page,
    int PageSize,
    AuditEventType? EventType,
    Guid? UserId,
    DateTimeOffset? From,
    DateTimeOffset? To) : IRequest<Result<PagedResult<AuditLogDto>>>;

public sealed class ListAuditLogsQueryHandler : IRequestHandler<ListAuditLogsQuery, Result<PagedResult<AuditLogDto>>>
{
    private readonly IAuditLogRepository _auditLogs;
    private readonly IMapper _mapper;

    public ListAuditLogsQueryHandler(IAuditLogRepository auditLogs, IMapper mapper)
    {
        _auditLogs = auditLogs;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<AuditLogDto>>> Handle(ListAuditLogsQuery request, CancellationToken cancellationToken)
    {
        var page = new PageQuery(request.Page, request.PageSize);
        var filter = new AuditLogFilter(
            request.EventType,
            request.UserId,
            request.From,
            request.To,
            page.Skip,
            page.NormalizedPageSize);

        var (items, total) = await _auditLogs.ListAsync(filter, cancellationToken);
        var dtos = items.Select(_mapper.Map<AuditLogDto>).ToArray();

        return Result<PagedResult<AuditLogDto>>.Success(
            new PagedResult<AuditLogDto>(dtos, page.NormalizedPage, page.NormalizedPageSize, total));
    }
}
