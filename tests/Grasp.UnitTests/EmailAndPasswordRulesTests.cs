using Grasp.Domain.Modules.Auth.Users;
using FluentAssertions;

namespace Grasp.UnitTests;

public sealed class EmailAndPasswordRulesTests
{
    [Theory]
    [InlineData("  User@Example.COM  ", "USER@EXAMPLE.COM")]
    [InlineData("user@example.com", "USER@EXAMPLE.COM")]
    [InlineData("ADMIN@EXAMPLE.COM", "ADMIN@EXAMPLE.COM")]
    public void Normalize_trims_and_uppercases(string input, string expected)
    {
        EmailNormalizer.Normalize(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("StrongPass123", 10, true)]
    [InlineData("short1", 10, false)]
    [InlineData("NoDigitsHere", 10, false)]
    [InlineData("1234567890", 10, false)]
    public void Password_requires_length_letters_and_digits(string password, int minLength, bool expected)
    {
        Grasp.Application.Modules.Auth.Security.PasswordRules.IsStrongEnough(password, minLength).Should().Be(expected);
    }
}
