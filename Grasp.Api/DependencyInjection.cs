using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Grasp.Api.Common;
using Grasp.Api.HealthChecks;
using Grasp.Api.Options;
using Grasp.Api.OpenApi;
using Grasp.Api.Realtime;
using Grasp.Api.Security;
using Grasp.Application.Common.Abstractions;
using Grasp.Application.Common.Abstractions.Realtime;
using Grasp.Application.Modules.Auth.Abstractions;
using Grasp.Application.Modules.Auth.Options;
using Grasp.Infrastructure.Modules.Auth.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.SignalR;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

namespace Grasp.Api;

public static class DependencyInjection
{
    public static IServiceCollection AddApiServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpCurrentUser>();
        services.AddScoped<IClientContext, HttpRequestClientContext>();

        services.AddControllers().AddJsonOptions(options =>
        {
            options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        });

        services.AddCors(options =>
        {
            var allowedOrigins = configuration
                .GetSection(HttpOptions.SectionName)
                .Get<HttpOptions>()?
                .AllowedOrigins ?? [];

            options.AddDefaultPolicy(policy =>
            {
                policy.AllowAnyHeader().AllowAnyMethod();

                if (allowedOrigins.Length == 0)
                {
                    policy.SetIsOriginAllowed(_ => false);
                }
                else if (allowedOrigins.Contains("*"))
                {
                    /* Только для dev: фронт на :5173 и телефон в LAN ходят в API напрямую */
                    policy.AllowAnyOrigin();
                }
                else
                {
                    policy.WithOrigins(allowedOrigins);
                }
            });
        });

        services.AddProblemDetails();
        services.AddHealthChecks().AddCheck<NpgsqlHealthCheck>("postgres", tags: ["ready"]);

        AddJwtAuthentication(services, configuration);

        services.AddAuthorization();
        services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();

        /* Realtime: изменения настроек разлетаются по всем сессиям пользователя */
        services.AddSignalR();
        services.AddSingleton<IUserIdProvider, SubUserIdProvider>();
        services.AddScoped<IAppsOrderNotifier, AppsOrderNotifier>();
        services.AddScoped<ISessionsNotifier, SessionsNotifier>();

        AddSwagger(services);
        AddRateLimiting(services, configuration);

        services.Configure<HttpOptions>(configuration.GetSection(HttpOptions.SectionName));
        services.Configure<SwaggerOptions>(configuration.GetSection(SwaggerOptions.SectionName));

        return services;
    }

    private static void AddJwtAuthentication(IServiceCollection services, IConfiguration configuration)
    {
        var jwt = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>()
            ?? throw new InvalidOperationException("Секция конфигурации Jwt не найдена.");

        if (jwt.SigningKey.Length < 32)
        {
            throw new InvalidOperationException("Jwt:SigningKey должен быть не короче 32 символов.");
        }

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(jwt.ClockSkewSeconds),
                    NameClaimType = System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub,
                    RoleClaimType = JwtClaims.Role
                };

                options.Events = new JwtBearerEvents
                {
                    /*
                     * Браузерный WebSocket не может передать заголовок
                     * Authorization, поэтому SignalR несёт access-токен
                     * в query string (стандартный приём для хабов).
                     */
                    OnMessageReceived = context =>
                    {
                        var accessToken = context.Request.Query["access_token"];

                        if (!string.IsNullOrEmpty(accessToken) &&
                            context.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                        {
                            context.Token = accessToken;
                        }

                        return Task.CompletedTask;
                    },
                    OnTokenValidated = async context =>
                    {
                        var subject = context.Principal?.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)?.Value;
                        var stamp = context.Principal?.FindFirst(JwtClaims.SecurityStamp)?.Value;
                        var session = context.Principal?.FindFirst(JwtClaims.Session)?.Value;

                        if (!Guid.TryParse(subject, out var userId) ||
                            !Guid.TryParse(stamp, out var securityStamp) ||
                            !Guid.TryParse(session, out var sessionId))
                        {
                            context.Fail("invalid_token_claims");
                            return;
                        }

                        var validator = context.HttpContext.RequestServices.GetRequiredService<ISecurityStampValidator>();
                        var isValid = await validator.IsValidAsync(userId, securityStamp, context.HttpContext.RequestAborted);

                        if (!isValid)
                        {
                            context.Fail("security_stamp_mismatch");
                            return;
                        }

                        /* Сессию могли закрыть на другом устройстве — токен сразу мёртв */
                        var sessionValidator = context.HttpContext.RequestServices.GetRequiredService<ISessionValidator>();
                        var sessionActive = await sessionValidator.IsActiveAsync(
                            userId,
                            sessionId,
                            context.HttpContext.RequestAborted);

                        if (!sessionActive)
                        {
                            context.Fail("session_revoked");
                        }
                    },
                    OnChallenge = async context =>
                    {
                        context.HandleResponse();

                        if (context.Response.HasStarted)
                        {
                            return;
                        }

                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;

                        var problem = new Microsoft.AspNetCore.Mvc.ProblemDetails
                        {
                            Status = StatusCodes.Status401Unauthorized,
                            Title = "Требуется аутентификация",
                            Detail = "Access-токен отсутствует, истёк или был отозван.",
                            Type = "https://httpstatuses.io/401"
                        };

                        problem.Extensions["code"] = "auth.unauthenticated";
                        problem.Extensions["traceId"] = context.HttpContext.TraceIdentifier;

                        await ProblemDetailsResponse.WriteAsync(context.HttpContext, problem, context.HttpContext.RequestAborted);
                    },
                    OnForbidden = async context =>
                    {
                        if (context.Response.HasStarted)
                        {
                            return;
                        }

                        context.Response.StatusCode = StatusCodes.Status403Forbidden;

                        var problem = new Microsoft.AspNetCore.Mvc.ProblemDetails
                        {
                            Status = StatusCodes.Status403Forbidden,
                            Title = "Доступ запрещён",
                            Detail = "Недостаточно прав для выполнения операции.",
                            Type = "https://httpstatuses.io/403"
                        };

                        problem.Extensions["code"] = "auth.forbidden";
                        problem.Extensions["traceId"] = context.HttpContext.TraceIdentifier;

                        await ProblemDetailsResponse.WriteAsync(context.HttpContext, problem, context.HttpContext.RequestAborted);
                    }
                };
            });
    }

    private static void AddSwagger(IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Grasp API",
                Version = "v1",
                Description = "Аутентификация, авторизация и управление пользователями."
            });

            options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "Вставьте access-токен без префикса Bearer."
            });

            options.AddSecurityRequirement(new OpenApiSecurityRequirement
            {
                [new OpenApiSecurityScheme
                {
                    Reference = new OpenApiReference
                    {
                        Type = ReferenceType.SecurityScheme,
                        Id = "Bearer"
                    }
                }] = []
            });

            options.OperationFilter<AuthExamplesOperationFilter>();
            options.SupportNonNullableReferenceTypes();
        });
    }

    private static void AddRateLimiting(IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection(RateLimitingOptions.SectionName).Get<RateLimitingOptions>()
            ?? new RateLimitingOptions();

        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            limiter.AddPolicy("auth", context => AuthPartition(context, options));
            limiter.AddPolicy("api", context => ApiPartition(context, options));

            limiter.OnRejected = async (context, cancellationToken) =>
            {
                if (context.HttpContext.Response.HasStarted)
                {
                    return;
                }

                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                context.HttpContext.Response.Headers.RetryAfter = "60";

                var problem = new Microsoft.AspNetCore.Mvc.ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = "Слишком много запросов",
                    Detail = "Превышен лимит запросов. Повторите попытку позже.",
                    Type = "https://httpstatuses.io/429"
                };

                problem.Extensions["code"] = "rate_limited";
                problem.Extensions["traceId"] = context.HttpContext.TraceIdentifier;

                await ProblemDetailsResponse.WriteAsync(context.HttpContext, problem, cancellationToken);
            };
        });
    }

    private static RateLimitPartition<string> AuthPartition(HttpContext context, RateLimitingOptions options)
    {
        if (!options.Enabled)
        {
            return RateLimitPartition.GetNoLimiter("auth-disabled");
        }

        var key = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = options.AuthPermitLimit,
            Window = options.AuthWindow,
            QueueLimit = 0,
            AutoReplenishment = true
        });
    }

    private static RateLimitPartition<string> ApiPartition(HttpContext context, RateLimitingOptions options)
    {
        if (!options.Enabled)
        {
            return RateLimitPartition.GetNoLimiter("api-disabled");
        }

        var key = context.User.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)?.Value
            ?? context.Connection.RemoteIpAddress?.ToString()
            ?? "unknown";

        return RateLimitPartition.GetFixedWindowLimiter($"api:{key}", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = options.ApiPermitLimit,
            Window = options.ApiWindow,
            QueueLimit = 0,
            AutoReplenishment = true
        });
    }
}
