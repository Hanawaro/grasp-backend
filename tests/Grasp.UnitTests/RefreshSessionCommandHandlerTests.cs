using Grasp.Application.Modules.Auth;
using Grasp.Application.Modules.Auth.Commands;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Application.Modules.Auth.Abstractions;
using Grasp.Application.Modules.Auditing;
using Grasp.Domain.Modules.Auth.Auditing;
using Grasp.Domain.Modules.Auth.Tokens;
using Grasp.UnitTests.TestSupport;
using FluentAssertions;
using Moq;

namespace Grasp.UnitTests;

public sealed class RefreshSessionCommandHandlerTests
{
    private const string RawToken = "raw-refresh-token";

    private readonly Mock<IRefreshTokenRepository> _tokens = new();
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IAuthSessionFactory> _sessions = new();
    private readonly Mock<IRefreshTokenGenerator> _generator = new();
    private readonly Mock<IAuditWriter> _audit = new();
    private readonly TestClock _clock = new();

    public RefreshSessionCommandHandlerTests()
    {
        _generator.Setup(generator => generator.Hash(RawToken)).Returns("hash");
        _tokens
            .Setup(repo => repo.FindByHashForUpdateAsync("hash", It.IsAny<CancellationToken>()))
            .ReturnsAsync((RefreshToken?)null);
    }

    private RefreshSessionCommandHandler CreateHandler() =>
        new(_tokens.Object, _users.Object, _sessions.Object, _generator.Object, _audit.Object, _clock);

    private void SetupToken(RefreshToken token)
    {
        _tokens
            .Setup(repo => repo.FindByHashForUpdateAsync("hash", It.IsAny<CancellationToken>()))
            .ReturnsAsync(token);
    }

    [Fact]
    public async Task Unknown_token_is_rejected()
    {
        var result = await CreateHandler().Handle(new RefreshSessionCommand(RawToken), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("auth.invalid_refresh_token");
    }

    [Fact]
    public async Task Expired_token_is_rejected_without_rotating()
    {
        var user = TestUsers.Create();
        SetupToken(TokenFactory.Refresh(user.Id, _clock.UtcNow, expiresAt: _clock.UtcNow.AddMinutes(-1)));

        var result = await CreateHandler().Handle(new RefreshSessionCommand(RawToken), CancellationToken.None);

        result.Error.Code.Should().Be("auth.refresh_token_expired");
        _tokens.Verify(repo => repo.RevokeAsync(
            It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Never);
        _sessions.Verify(
            factory => factory.CreateAsync(It.IsAny<Grasp.Domain.Modules.Auth.Users.User>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Reused_revoked_token_revokes_only_its_session()
    {
        var user = TestUsers.Create();
        var token = TokenFactory.Refresh(user.Id, _clock.UtcNow.AddMinutes(-10), revokedAt: _clock.UtcNow.AddMinutes(-5));
        SetupToken(token);

        var result = await CreateHandler().Handle(new RefreshSessionCommand(RawToken), CancellationToken.None);

        result.Error.Code.Should().Be("auth.refresh_reuse_detected");
        _tokens.Verify(repo => repo.RevokeSessionAsync(
            user.Id,
            token.SessionId,
            TokenRevocationReasons.ReuseDetected,
            _clock.UtcNow,
            It.IsAny<CancellationToken>()), Times.Once);
        _tokens.Verify(repo => repo.RevokeAllForUserAsync(
            It.IsAny<Guid>(),
            It.IsAny<string>(),
            It.IsAny<DateTimeOffset>(),
            It.IsAny<CancellationToken>()), Times.Never);
        _audit.Verify(writer => writer.WriteAsync(
            user.Id,
            AuditEventType.RefreshTokenReuseDetected,
            false,
            It.IsAny<object?>(),
            It.IsAny<CancellationToken>()), Times.Once);
        _sessions.Verify(
            factory => factory.CreateAsync(It.IsAny<Grasp.Domain.Modules.Auth.Users.User>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Valid_token_is_rotated_and_new_pair_is_returned()
    {
        var user = TestUsers.Create();
        var token = TokenFactory.Refresh(user.Id, _clock.UtcNow);
        var newRefresh = TokenFactory.Refresh(user.Id, _clock.UtcNow);
        var response = TokenFactory.Response("new-access", "new-refresh");

        SetupToken(token);
        _users
            .Setup(repo => repo.FindByIdAsync(user.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        _sessions
            .Setup(factory => factory.CreateAsync(user, It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AuthSession(response, newRefresh));

        var result = await CreateHandler().Handle(new RefreshSessionCommand(RawToken), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.RefreshToken.Should().Be("new-refresh");
        _tokens.Verify(repo => repo.RevokeAsync(
            token.Id,
            TokenRevocationReasons.Rotated,
            newRefresh.Id,
            _clock.UtcNow,
            It.IsAny<CancellationToken>()), Times.Once);
    }
}
