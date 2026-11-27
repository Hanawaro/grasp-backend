using Grasp.Application.Modules.Auth.Commands;
using Grasp.Application.Common.Exceptions;
using Grasp.Application.Modules.Auth.Options;
using FluentAssertions;
using FluentValidation;
using Microsoft.Extensions.Options;

namespace Grasp.UnitTests;

public sealed class RegisterUserValidatorTests
{
    private static RegisterUserCommandValidator CreateValidator() =>
        new(Options.Create(new AuthSecurityOptions { PasswordMinLength = 10 }));

    [Theory]
    [InlineData("not-an-email", "StrongPass123")]
    [InlineData("user@example.com", "short1")]
    [InlineData("user@example.com", "nodigitsatall")]
    [InlineData("", "StrongPass123")]
    public async Task Invalid_requests_are_rejected(string email, string password)
    {
        var result = await CreateValidator().ValidateAsync(new RegisterUserCommand(email, password));

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task Valid_request_passes()
    {
        var result = await CreateValidator().ValidateAsync(new RegisterUserCommand("user@example.com", "StrongPass123"));

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task Validation_behavior_throws_with_grouped_errors()
    {
        var behavior = new Grasp.Application.Common.Behaviors.ValidationBehavior<RegisterUserCommand, Grasp.Application.Common.Result>(
            [CreateValidator()]);

        var act = () => behavior.Handle(
            new RegisterUserCommand("bad", "short"),
            () => Task.FromResult(Grasp.Application.Common.Result.Success()),
            CancellationToken.None);

        var exception = await act.Should().ThrowAsync<RequestValidationException>();
        exception.Which.Errors.Should().ContainKey("Email");
        exception.Which.Errors.Should().ContainKey("Password");
    }
}
