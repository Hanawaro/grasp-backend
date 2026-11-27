using Grasp.Application.Modules.Auth.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Grasp.Application.Modules.Auth;

public static class DependencyInjection
{
    public static IServiceCollection AddAuthModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IAuthSessionFactory, AuthSessionFactory>();

        services.AddOptions<AuthSecurityOptions>()
            .Bind(configuration.GetSection(AuthSecurityOptions.SectionName))
            .Validate(
                options => options.PasswordMinLength >= 4,
                "Auth:PasswordMinLength должен быть не меньше 4.")
            .Validate(
                options => options.MaxFailedLoginAttempts >= 1,
                "Auth:MaxFailedLoginAttempts должен быть не меньше 1.")
            .Validate(
                options => options.LockoutDuration > TimeSpan.Zero,
                "Auth:LockoutDuration должен быть положительным.")
            .Validate(
                options => options.PasswordHashWorkFactor is >= 4 and <= 16,
                "Auth:PasswordHashWorkFactor должен быть в диапазоне 4..16.")
            .ValidateOnStart();

        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.Issuer) && !string.IsNullOrWhiteSpace(options.Audience),
                "Jwt:Issuer и Jwt:Audience обязательны.")
            .Validate(
                options => options.SigningKey.Length >= 32,
                "Jwt:SigningKey должен быть не короче 32 символов.")
            .Validate(
                options => options.AccessTokenLifetime > TimeSpan.Zero && options.AccessTokenLifetime <= TimeSpan.FromHours(1),
                "Jwt:AccessTokenLifetime должен быть в диапазоне (0; 1 час].")
            .Validate(
                options => options.RefreshTokenLifetime > TimeSpan.FromHours(1),
                "Jwt:RefreshTokenLifetime должен быть больше часа.")
            .ValidateOnStart();

        services.AddOptions<EmailOptions>()
            .Bind(configuration.GetSection(EmailOptions.SectionName));

        return services;
    }
}
