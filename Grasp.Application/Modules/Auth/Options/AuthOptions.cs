namespace Grasp.Application.Modules.Auth.Options;

public sealed class AuthSecurityOptions
{
    public const string SectionName = "Auth";

    public int PasswordMinLength { get; set; } = 10;

    public int PasswordHashWorkFactor { get; set; } = 12;

    public int MaxFailedLoginAttempts { get; set; } = 5;

    public TimeSpan LockoutDuration { get; set; } = TimeSpan.FromMinutes(15);

    public TimeSpan EmailConfirmationTokenLifetime { get; set; } = TimeSpan.FromHours(24);

    public TimeSpan PasswordResetTokenLifetime { get; set; } = TimeSpan.FromHours(1);

    public bool RequireConfirmedEmailForLogin { get; set; } = true;
}

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "grasp";

    public string Audience { get; set; } = "grasp-clients";

    public string SigningKey { get; set; } = string.Empty;

    public TimeSpan AccessTokenLifetime { get; set; } = TimeSpan.FromMinutes(15);

    public TimeSpan RefreshTokenLifetime { get; set; } = TimeSpan.FromDays(30);

    public int ClockSkewSeconds { get; set; } = 30;
}

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public string PublicAppBaseUrl { get; set; } = "https://localhost:5001";

    public string FromAddress { get; set; } = "no-reply@grasp.local";

    public string FromName { get; set; } = "Grasp";
}
