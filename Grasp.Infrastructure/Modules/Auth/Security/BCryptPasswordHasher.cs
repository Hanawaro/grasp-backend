using Grasp.Application.Modules.Auth.Abstractions;
using Grasp.Application.Modules.Auth.Options;
using Microsoft.Extensions.Options;

namespace Grasp.Infrastructure.Modules.Auth.Security;

internal sealed class BCryptPasswordHasher : IPasswordHasher
{
    private readonly int _workFactor;

    public BCryptPasswordHasher(IOptions<AuthSecurityOptions> options)
    {
        _workFactor = options.Value.PasswordHashWorkFactor;

        // Считаем один раз на процесс: используется только для выравнивания времени.
        DummyHash = BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString("N"), _workFactor);
    }

    public string DummyHash { get; }

    public string Hash(string password) => BCrypt.Net.BCrypt.HashPassword(password, _workFactor);

    public bool Verify(string password, string passwordHash)
    {
        try
        {
            return BCrypt.Net.BCrypt.Verify(password, passwordHash);
        }
        catch (Exception ex) when (ex is BCrypt.Net.SaltParseException or ArgumentException)
        {
            return false;
        }
    }
}
