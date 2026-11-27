using System.Security.Cryptography;
using System.Text;
using Grasp.Application.Modules.Auth.Abstractions;

namespace Grasp.Infrastructure.Modules.Auth.Security;

/// <summary>
/// Refresh-токен — 256 бит энтропии в Base64Url. В БД лежит только SHA-256,
/// поэтому по дампу базы нельзя восстановить действующие токены.
/// </summary>
internal sealed class RefreshTokenGenerator : IRefreshTokenGenerator
{
    private const int TokenByteLength = 32;

    public GeneratedRefreshToken Generate()
    {
        var bytes = RandomNumberGenerator.GetBytes(TokenByteLength);
        var token = Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

        return new GeneratedRefreshToken(token, Hash(token));
    }

    public string Hash(string token)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
