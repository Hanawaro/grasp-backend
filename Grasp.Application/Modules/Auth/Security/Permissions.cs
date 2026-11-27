namespace Grasp.Application.Modules.Auth.Security;

/// <summary>
/// Коды прав. Дублируются в миграции (seed) — это осознанно: БД не должна
/// зависеть от сборки приложения, а приложение — доверять данным из БД как политике.
/// </summary>
public static class Permissions
{
    public const string UsersRead = "users.read";
    public const string UsersManage = "users.manage";
    public const string UsersManageRoles = "users.manage_roles";
    public const string SessionsRevoke = "sessions.revoke";
    public const string RolesRead = "roles.read";
    public const string AuditRead = "audit.read";
}
