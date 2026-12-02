using Grasp.Application.Modules.Auth;
using Grasp.Application.Modules.Auth.Commands;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Application.Common.Abstractions.Realtime;
using Grasp.Application.Modules.Auth.Abstractions;
using Grasp.Application.Modules.Auditing;
using Grasp.Application.Modules.Auth.Options;
using Grasp.Application.Modules.Auth.Security;
using Grasp.Domain.Modules.Auth.Auditing;
using Grasp.Domain.Modules.Auth.Users;
using Grasp.UnitTests.TestSupport;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Moq;

namespace Grasp.UnitTests;

public sealed class LoginUserCommandHandlerTests
{
    private const string Password = "StrongPass123";

    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IPasswordHasher> _hasher = new();
    private readonly Mock<IAuthSessionFactory> _sessions = new();
    private readonly Mock<IAuditWriter> _audit = new();
    private readonly Mock<ISessionsNotifier> _sessionsNotifier = new();
    private readonly TestClock _clock = new();
    private readonly AuthSecurityOptions _options = new()
    {
        MaxFailedLoginAttempts = 3,
        LockoutDuration = TimeSpan.FromMinutes(15),
        RequireConfirmedEmailForLogin = true
    };

    public LoginUserCommandHandlerTests()
    {
        _hasher.SetupGet(hasher => hasher.DummyHash).Returns("dummy-hash");
    }

    private LoginUserCommandHandler CreateHandler() =>
        new(_users.Object, _hasher.Object, _sessions.Object, _audit.Object, _sessionsNotifier.Object, _clock, Options.Create(_options));

    [Fact]
    public async Task Unknown_email_returns_invalid_credentials_without_revealing_account_existence()
    {
        _users
            .Setup(repo => repo.FindByNormalizedEmailAsync("USER@EXAMPLE.COM", It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);

        var result = await CreateHandler().Handle(new LoginUserCommand("user@example.com", Password), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(AuthErrors.InvalidCredentials);
        _hasher.Verify(hasher => hasher.Verify(Password, "dummy-hash"), Times.Once);
        _sessions.Verify(
            factory => factory.CreateAsync(It.IsAny<User>(), null, It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Locked_account_is_rejected_before_password_check()
    {
        var user = TestUsers.Create(lockoutEnd: _clock.UtcNow.AddMinutes(5));
        _users
            .Setup(repo => repo.FindByNormalizedEmailAsync(user.NormalizedEmail, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);

        var result = await CreateHandler().Handle(new LoginUserCommand(user.Email, Password), CancellationToken.None);

        result.Error.Should().Be(AuthErrors.AccountLocked);
        _hasher.Verify(hasher => hasher.Verify(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task Wrong_password_increments_counter_and_returns_generic_error()
    {
        var user = TestUsers.Create();
        _users
            .Setup(repo => repo.FindByNormalizedEmailAsync(user.NormalizedEmail, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        _hasher.Setup(hasher => hasher.Verify(Password, user.PasswordHash)).Returns(false);
        _users
            .Setup(repo => repo.RegisterFailedLoginAsync(
                user.Id,
                _options.MaxFailedLoginAttempts,
                _clock.UtcNow.Add(_options.LockoutDuration),
                _clock.UtcNow,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FailedLoginState(1, null));

        var result = await CreateHandler().Handle(new LoginUserCommand(user.Email, Password), CancellationToken.None);

        result.Error.Should().Be(AuthErrors.InvalidCredentials);
        _audit.Verify(writer => writer.WriteAsync(
            user.Id,
            AuditEventType.LoginFailed,
            false,
            It.IsAny<object?>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Wrong_password_on_last_attempt_returns_locked()
    {
        var user = TestUsers.Create();
        _users
            .Setup(repo => repo.FindByNormalizedEmailAsync(user.NormalizedEmail, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        _hasher.Setup(hasher => hasher.Verify(Password, user.PasswordHash)).Returns(false);
        _users
            .Setup(repo => repo.RegisterFailedLoginAsync(
                user.Id,
                _options.MaxFailedLoginAttempts,
                _clock.UtcNow.Add(_options.LockoutDuration),
                _clock.UtcNow,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FailedLoginState(_options.MaxFailedLoginAttempts, _clock.UtcNow.Add(_options.LockoutDuration)));

        var result = await CreateHandler().Handle(new LoginUserCommand(user.Email, Password), CancellationToken.None);

        result.Error.Should().Be(AuthErrors.AccountLocked);
        _audit.Verify(writer => writer.WriteAsync(
            user.Id,
            AuditEventType.LoginLockedOut,
            false,
            It.IsAny<object?>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Unconfirmed_email_is_rejected_when_policy_requires_confirmation()
    {
        var user = TestUsers.Create(confirmed: false);
        _users
            .Setup(repo => repo.FindByNormalizedEmailAsync(user.NormalizedEmail, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        _hasher.Setup(hasher => hasher.Verify(Password, user.PasswordHash)).Returns(true);

        var result = await CreateHandler().Handle(new LoginUserCommand(user.Email, Password), CancellationToken.None);

        result.Error.Should().Be(AuthErrors.EmailNotConfirmed);
        _sessions.Verify(
            factory => factory.CreateAsync(It.IsAny<User>(), null, It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Successful_login_resets_counters_and_issues_tokens()
    {
        var user = TestUsers.Create();
        var response = TokenFactory.Response();
        var refreshToken = TokenFactory.Refresh(user.Id, _clock.UtcNow);

        _users
            .Setup(repo => repo.FindByNormalizedEmailAsync(user.NormalizedEmail, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        _hasher.Setup(hasher => hasher.Verify(Password, user.PasswordHash)).Returns(true);
        _sessions
            .Setup(factory => factory.CreateAsync(user, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AuthSession(response, refreshToken));

        var result = await CreateHandler().Handle(new LoginUserCommand(user.Email, Password), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.AccessToken.Should().Be(response.AccessToken);
        result.Value.RefreshToken.Should().Be(response.RefreshToken);

        _users.Verify(
            repo => repo.RecordSuccessfulLoginAsync(user.Id, _clock.UtcNow, It.IsAny<CancellationToken>()),
            Times.Once);
        _audit.Verify(writer => writer.WriteAsync(
            user.Id,
            AuditEventType.LoginSucceeded,
            true,
            It.IsAny<object?>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Unconfirmed_email_is_allowed_when_confirmation_is_disabled()
    {
        _options.RequireConfirmedEmailForLogin = false;

        var user = TestUsers.Create(confirmed: false);
        var response = TokenFactory.Response();

        _users
            .Setup(repo => repo.FindByNormalizedEmailAsync(user.NormalizedEmail, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        _hasher.Setup(hasher => hasher.Verify(Password, user.PasswordHash)).Returns(true);
        _sessions
            .Setup(factory => factory.CreateAsync(user, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AuthSession(response, TokenFactory.Refresh(user.Id, _clock.UtcNow)));

        var result = await CreateHandler().Handle(new LoginUserCommand(user.Email, Password), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.AccessToken.Should().Be(response.AccessToken);
    }
}
