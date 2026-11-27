namespace Grasp.Domain.Modules.Auth.Roles;

public sealed class Role
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string[] Permissions { get; init; } = [];
}

public static class RoleNames
{
    public const string Admin = "admin";
    public const string User = "user";
}
