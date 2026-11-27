namespace Grasp.IntegrationTests.Infrastructure;

[CollectionDefinition(CollectionName)]
public sealed class AuthApiCollection : ICollectionFixture<AuthApiFixture>
{
    public const string CollectionName = "auth-api";
}
