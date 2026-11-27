using Grasp.Application.Modules.Auth.Abstractions;
using Grasp.Application.Modules.Auth.Options;
using Grasp.Infrastructure.Modules.Auth.Security;
using FluentAssertions;
using Microsoft.Extensions.Options;

namespace Grasp.UnitTests;

public sealed class PasswordAndTokenSecurityTests
{
    private static IPasswordHasher CreateHasher() =>
        new BCryptPasswordHasher(Options.Create(new AuthSecurityOptions { PasswordHashWorkFactor = 4 }));

    [Fact]
    public void Hash_is_not_plaintext_and_verify_succeeds()
    {
        var hasher = CreateHasher();
        var hash = hasher.Hash("StrongPass123");

        hash.Should().NotBe("StrongPass123");
        hasher.Verify("StrongPass123", hash).Should().BeTrue();
        hasher.Verify("WrongPass123", hash).Should().BeFalse();
    }

    [Fact]
    public void Same_password_produces_different_hashes()
    {
        var hasher = CreateHasher();

        hasher.Hash("StrongPass123").Should().NotBe(hasher.Hash("StrongPass123"));
    }

    [Fact]
    public void Verify_returns_false_for_malformed_hash()
    {
        var hasher = CreateHasher();

        hasher.Verify("StrongPass123", "not-a-bcrypt-hash").Should().BeFalse();
    }

    [Fact]
    public void Refresh_tokens_are_unique_and_hash_is_stable()
    {
        IRefreshTokenGenerator generator = new RefreshTokenGenerator();

        var first = generator.Generate();
        var second = generator.Generate();

        first.Token.Should().NotBe(second.Token);
        first.Hash.Should().HaveLength(64).And.MatchRegex("^[0-9a-f]{64}$");
        generator.Hash(first.Token).Should().Be(first.Hash);
        generator.Hash(first.Token).Should().NotBe(first.Token);
    }
}
