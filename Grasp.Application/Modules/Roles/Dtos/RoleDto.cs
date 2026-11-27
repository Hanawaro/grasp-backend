namespace Grasp.Application.Modules.Roles.Dtos;

public sealed class RoleDto
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public IReadOnlyList<string> Permissions { get; set; } = [];
}
