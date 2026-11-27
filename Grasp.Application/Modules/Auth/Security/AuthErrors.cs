using Grasp.Application.Common;

namespace Grasp.Application.Modules.Auth.Security;

public static class AuthErrors
{
    public static readonly Error InvalidCredentials =
        new("auth.invalid_credentials", "Неверный email или пароль.", ErrorType.Unauthorized);

    public static readonly Error EmailAlreadyRegistered =
        new("auth.email_taken", "Пользователь с таким email уже зарегистрирован.", ErrorType.Conflict);

    public static readonly Error AccountLocked =
        new("auth.account_locked", "Учётная запись временно заблокирована из-за неудачных попыток входа.", ErrorType.Locked);

    public static readonly Error AccountSuspended =
        new("auth.account_suspended", "Учётная запись заблокирована администратором.", ErrorType.Forbidden);

    public static readonly Error EmailNotConfirmed =
        new("auth.email_not_confirmed", "Email не подтверждён. Проверьте почту.", ErrorType.Forbidden);

    public static readonly Error InvalidToken =
        Error.Field("token", "Ссылка недействительна или истекла.", "auth.invalid_token");

    public static readonly Error InvalidRefreshToken =
        new("auth.invalid_refresh_token", "Refresh-токен недействителен.", ErrorType.Unauthorized);

    public static readonly Error RefreshTokenExpired =
        new("auth.refresh_token_expired", "Срок действия сессии истёк, войдите заново.", ErrorType.Unauthorized);

    public static readonly Error RefreshTokenReuse =
        new("auth.refresh_reuse_detected", "Обнаружено повторное использование токена. Все сессии отозваны.", ErrorType.Unauthorized);

    public static readonly Error NotAuthenticated =
        new("auth.not_authenticated", "Требуется аутентификация.", ErrorType.Unauthorized);

    public static readonly Error UserNotFound =
        new("users.not_found", "Пользователь не найден.", ErrorType.NotFound);

    public static readonly Error RoleNotFound =
        new("roles.not_found", "Роль не найдена.", ErrorType.NotFound);

    public static readonly Error SamePassword =
        Error.Field("newPassword", "Новый пароль должен отличаться от текущего.", "auth.same_password");

    public static readonly Error CannotChangeOwnStatus =
        new("users.cannot_change_own_status", "Нельзя изменить статус собственной учётной записи.", ErrorType.Conflict);

    public static readonly Error SameRole =
        new("users.role_already_assigned", "Роль уже назначена пользователю.", ErrorType.Conflict);

    public static Error NotFound(string code, string message) => Error.NotFound(code, message);

    public static Error Unexpected(string code, string message) => Error.Unexpected(code, message);
}
