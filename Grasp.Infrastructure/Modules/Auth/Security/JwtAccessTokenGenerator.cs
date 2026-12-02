using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Grasp.Application.Modules.Auth.Abstractions;
using Grasp.Application.Modules.Auth.Options;
using Grasp.Domain.Modules.Auth.Users;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Grasp.Infrastructure.Modules.Auth.Security;

internal sealed class JwtAccessTokenGenerator : IAccessTokenGenerator
{
    private readonly IOptions<JwtOptions> _options;

    public JwtAccessTokenGenerator(IOptions<JwtOptions> options)
    {
        _options = options;
    }

    public AccessToken Create(
        User user,
        IReadOnlyCollection<string> roles,
        IReadOnlyCollection<string> permissions,
        Guid sessionId,
        DateTimeOffset now)
    {
        var options = _options.Value;
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.SigningKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var expiresAt = now.Add(options.AccessTokenLifetime);

        var claims = new List<Claim>(4 + roles.Count + permissions.Count)
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new(JwtRegisteredClaimNames.Iat, now.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture), ClaimValueTypes.Integer64),
            new(JwtClaims.Session, sessionId.ToString()),
            new(JwtClaims.SecurityStamp, user.SecurityStamp.ToString())
        };

        claims.AddRange(roles.Select(role => new Claim(JwtClaims.Role, role)));
        claims.AddRange(permissions.Select(permission => new Claim(JwtClaims.Permission, permission)));

        var token = new JwtSecurityToken(
            issuer: options.Issuer,
            audience: options.Audience,
            claims: claims,
            notBefore: now.UtcDateTime,
            expires: expiresAt.UtcDateTime,
            signingCredentials: credentials);

        return new AccessToken(new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }
}

public static class JwtClaims
{
    public const string Role = "role";
    public const string Permission = "permission";
    public const string Session = "sid";
    public const string SecurityStamp = "stamp";
}
