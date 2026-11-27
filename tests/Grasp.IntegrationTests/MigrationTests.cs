using Grasp.IntegrationTests.Infrastructure;
using FluentAssertions;

namespace Grasp.IntegrationTests;

[Collection(AuthApiCollection.CollectionName)]
public sealed class MigrationTests
{
    private readonly AuthApiFixture _fixture;

    public MigrationTests(AuthApiFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Migrations_are_idempotent_and_applied_once()
    {
        var before = await _fixture.GetAppliedMigrationsCountAsync();

        await _fixture.MigrateAgainAsync();

        var after = await _fixture.GetAppliedMigrationsCountAsync();

        after.Should().Be(before);
        after.Should().BeGreaterThanOrEqualTo(2);
    }
}
