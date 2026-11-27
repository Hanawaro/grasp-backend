using Grasp.Application.Modules.Auth.Commands;
using Grasp.Application.Common.Abstractions;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Application.Modules.Auth.Abstractions;
using Grasp.Application.Modules.Auditing;
using Grasp.Application.Modules.Auth.Security;
using Grasp.Domain.Modules.Auth.Auditing;
using Grasp.Domain.Modules.Auth.Users;
using Grasp.UnitTests.TestSupport;
using FluentAssertions;
using Moq;

namespace Grasp.UnitTests;

public sealed class ChangePasswordCommandHandlerTests
{
    private const string CurrentPassword = "StrongPass123";
    private const string NewPassword = "NewStrongPass456";

    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IRefreshTokenRepository> _tokens = new();
    private readonly Mock<IPasswordHasher> _hasher = new();
    private readonly Mock<IAuditWriter> _audit = new();
    private readonly Mock<ICurrentUser> _currentUser = new();
    private readonly TestClock _clock = new();

    private ChangePasswordCommandHandler CreateHandler() =>
        new(_users.Object, _tokens.Object, _hasher.Object, _audit.Object, _currentUser.Object, _clock);

    [Fact]
    public async Task Unauthenticated_request_is_rejected()
    {
        _currentUser.SetupGet(user => user.UserId).Returns((Guid?)null);

        var result = await CreateHandler().Handle(new ChangePasswordCommand(CurrentPassword, NewPassword), CancellationToken.None);

        result.Error.Should().Be(AuthErrors.NotAuthenticated);
    }

    [Fact]
    public async Task Wrong_current_password_is_rejected_and_not_changed()
    {
        var user = TestUsers.Create();
        _currentUser.SetupGet(current => current.UserId).Returns(user.Id);
        _users.Setup(repo => repo.FindByIdAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        _hasher.Setup(hasher => hasher.Verify(CurrentPassword, user.PasswordHash)).Returns(false);

        var result = await CreateHandler().Handle(new ChangePasswordCommand(CurrentPassword, NewPassword), CancellationToken.None);

        result.Error.Should().Be(AuthErrors.InvalidCredentials);
        _users.Verify(repo => repo.ChangePasswordAsync(
            It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Reusing_current_password_is_rejected()
    {
        var user = TestUsers.Create();
        _currentUser.SetupGet(current => current.UserId).Returns(user.Id);
        _users.Setup(repo => repo.FindByIdAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        _hasher.Setup(hasher => hasher.Verify(CurrentPassword, user.PasswordHash)).Returns(true);
        _hasher.Setup(hasher => hasher.Verify(NewPassword, user.PasswordHash)).Returns(true);

        var result = await CreateHandler().Handle(new ChangePasswordCommand(CurrentPassword, NewPassword), CancellationToken.None);

        result.Error.Should().Be(AuthErrors.SamePassword);
        _tokens.Verify(repo => repo.RevokeAllForUserAsync(
            It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Successful_change_revokes_all_sessions_and_audits()
    {
        var user = TestUsers.Create();
        _currentUser.SetupGet(current => current.UserId).Returns(user.Id);
        _users.Setup(repo => repo.FindByIdAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        _hasher.Setup(hasher => hasher.Verify(CurrentPassword, user.PasswordHash)).Returns(true);
        _hasher.Setup(hasher => hasher.Verify(NewPassword, user.PasswordHash)).Returns(false);
        _hasher.Setup(hasher => hasher.Hash(NewPassword)).Returns("new-hash");
        _users.Setup(repo => repo.ChangePasswordAsync(
                user.Id, "new-hash", It.IsAny<Guid>(), _clock.UtcNow, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await CreateHandler().Handle(new ChangePasswordCommand(CurrentPassword, NewPassword), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _tokens.Verify(repo => repo.RevokeAllForUserAsync(
            user.Id,
            TokenRevocationReasons.PasswordChanged,
            _clock.UtcNow,
            It.IsAny<CancellationToken>()), Times.Once);
        _audit.Verify(writer => writer.WriteAsync(
            user.Id,
            AuditEventType.PasswordChanged,
            true,
            It.IsAny<object?>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }
}
