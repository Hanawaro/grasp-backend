namespace Grasp.Domain.Modules.Auth.Users;

/// <summary>
/// Единое правило нормализации email. Должно совпадать с тем, что использует БД
/// (unique index по normalized_email), иначе логин начнёт промахиваться.
/// </summary>
public static class EmailNormalizer
{
    public static string Normalize(string email) => email.Trim().ToUpperInvariant();

    public static string Trim(string email) => email.Trim();
}
