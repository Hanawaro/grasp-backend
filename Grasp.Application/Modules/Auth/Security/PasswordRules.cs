namespace Grasp.Application.Modules.Auth.Security;

public static class PasswordRules
{
    public static bool IsStrongEnough(string password, int minLength)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < minLength)
        {
            return false;
        }

        var hasLetter = false;
        var hasDigit = false;

        foreach (var ch in password)
        {
            hasLetter |= char.IsLetter(ch);
            hasDigit |= char.IsDigit(ch);
        }

        return hasLetter && hasDigit;
    }
}
