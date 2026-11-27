using Grasp.Application.Common;
using Grasp.Application.Common.Abstractions;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Application.Modules.Auditing;
using Grasp.Application.Modules.Auth.Security;
using Grasp.Domain.Modules.Auth.Auditing;
using FluentValidation;
using MediatR;

namespace Grasp.Application.Modules.Users.Commands;

public sealed record AssignRoleCommand(Guid UserId, string RoleName) : IRequest<Result>, ITransactionalRequest;

public sealed class AssignRoleCommandValidator : AbstractValidator<AssignRoleCommand>
{
    public AssignRoleCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.RoleName).NotEmpty().MaximumLength(64);
    }
}

public sealed class AssignRoleCommandHandler : IRequestHandler<AssignRoleCommand, Result>
{
    private readonly IUserRepository _users;
    private readonly IRoleRepository _roles;
    private readonly IAuditWriter _auditWriter;
    private readonly IClock _clock;

    public AssignRoleCommandHandler(
        IUserRepository users,
        IRoleRepository roles,
        IAuditWriter auditWriter,
        IClock clock)
    {
        _users = users;
        _roles = roles;
        _auditWriter = auditWriter;
        _clock = clock;
    }

    public async Task<Result> Handle(AssignRoleCommand request, CancellationToken cancellationToken)
    {
        var user = await _users.FindByIdAsync(request.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure(AuthErrors.UserNotFound);
        }

        var role = await _roles.FindByNameAsync(request.RoleName.Trim(), cancellationToken);
        if (role is null)
        {
            return Result.Failure(AuthErrors.RoleNotFound);
        }

        var now = _clock.UtcNow;
        var assigned = await _roles.AssignAsync(user.Id, role.Name, now, cancellationToken);
        if (!assigned)
        {
            return Result.Failure(AuthErrors.SameRole);
        }

        // Права попали в уже выданные access-токены — инвалидируем их, refresh остаётся рабочим.
        await _users.RotateSecurityStampAsync(user.Id, Guid.NewGuid(), now, cancellationToken);
        await _auditWriter.WriteAsync(user.Id, AuditEventType.RoleAssigned, true, new { role = role.Name }, cancellationToken);

        return Result.Success();
    }
}
