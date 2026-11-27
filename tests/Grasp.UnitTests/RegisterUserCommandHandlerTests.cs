using Grasp.Application.Modules.Auth.Commands;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Application.Modules.Auth.Abstractions;
using Grasp.Application.Modules.Auditing;
using Grasp.Application.Modules.Auth.Options;
using Grasp.Application.Modules.Auth.Security;
using Grasp.Domain.Modules.Auth.Auditing;
using Grasp.Domain.Modules.Auth.Tokens;
using Grasp.Domain.Modules.Auth.Users;
using Grasp.UnitTests.TestSupport;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Moq;

namespace Grasp.UnitTests;

public sealed class RegisterUserCommandHandlerTests
{
    private const string Password = "StrongPass123";

    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IRoleRepository> _roles = new();
    private readonly Mock<IUserTokenRepository> _userTokens = new();
    private readonly Mock<IPasswordHasher> _hasher = new();
    private readonly Mock<IRefreshTokenGenerator> _generator = new();
    private readonly Mock<IEmailSender> _emailSender = new();
    private readonly Mock<IAuditWriter> _audit = new();
    private readonly TestClock _clock = new();

    public RegisterUserCommandHandlerTests()
    {
        _hasher.Setup(hasher => hasher.Hash(Password)).Returns("bcrypt-hash");
        _generator.Setup(generator => generator.Generate()).Returns(new GeneratedRefreshToken("token", "token-hash"));
        _userTokens
            .Setup(repo => repo.InvalidateActiveAsync(It.IsAny<Guid>(), UserTokenPurpose.EmailVerification, It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(0);
    }

    private RegisterUserCommandHandler CreateHandler(bool requireEmailConfirmation = true) =>
        new(
            _users.Object,
            _roles.Object,
            _userTokens.Object,
            _hasher.Object,
            _generator.Object,
            _emailSender.Object,
            _audit.Object,
            _clock,
            Options.Create(new AuthSecurityOptions
            {
                RequireConfirmedEmailForLogin = requireEmailConfirmation
            }));

    [Fact]
    public async Task Duplicate_email_is_reported_as_conflict_without_sending_email()
    {
        _users.Setup(repo => repo.TryInsertAsync(It.IsAny<User>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await CreateHandler().Handle(new RegisterUserCommand("user@example.com", Password), CancellationToken.None);

        result.Error.Should().Be(AuthErrors.EmailAlreadyRegistered);
        _emailSender.Verify(sender => sender.SendEmailConfirmationAsync(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        _roles.Verify(repo => repo.AssignAsync(
            It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Successful_registration_persists_normalized_email_assigns_role_and_sends_confirmation()
    {
        User? insertedUser = null;
        _users
            .Setup(repo => repo.TryInsertAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()))
            .Callback<User, CancellationToken>((user, _) => insertedUser = user)
            .ReturnsAsync(true);

        var result = await CreateHandler().Handle(new RegisterUserCommand("  User@Example.com ", Password), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.UserId.Should().Be(insertedUser!.Id);
        result.Value.EmailConfirmationRequired.Should().BeTrue();

        insertedUser.NormalizedEmail.Should().Be("USER@EXAMPLE.COM");
        insertedUser.PasswordHash.Should().Be("bcrypt-hash");

        _roles.Verify(repo => repo.AssignAsync(
            insertedUser.Id,
            Grasp.Domain.Modules.Auth.Roles.RoleNames.User,
            _clock.UtcNow,
            It.IsAny<CancellationToken>()), Times.Once);

        _emailSender.Verify(sender => sender.SendEmailConfirmationAsync(
            insertedUser.Email, "token", It.IsAny<CancellationToken>()), Times.Once);

        _audit.Verify(writer => writer.WriteAsync(
            insertedUser.Id,
            AuditEventType.UserRegistered,
            true,
            It.IsAny<object?>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Registration_reports_no_confirmation_requirement_when_email_verification_is_disabled()
    {
        _users
            .Setup(repo => repo.TryInsertAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await CreateHandler(requireEmailConfirmation: false)
            .Handle(new RegisterUserCommand("user@example.com", Password), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.EmailConfirmationRequired.Should().BeFalse();
    }
}
