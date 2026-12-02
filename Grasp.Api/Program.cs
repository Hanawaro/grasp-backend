using System.Text;
using Grasp.Api;
using Grasp.Api.Middleware;
using Grasp.Api.Options;
using Grasp.Application;
using Grasp.Infrastructure;
using Grasp.Infrastructure.Common.Migrations;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Serilog;

// Читаемые русские сообщения в консоли Windows.
Console.OutputEncoding = Encoding.UTF8;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, services, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext());

builder.Services.AddApplication(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApiServices(builder.Configuration);

var app = builder.Build();

var migrationAction = args.Any(arg => arg.Equals("--migrate", StringComparison.OrdinalIgnoreCase))
    ? "migrate"
    : args.Any(arg => arg.Equals("--rollback-all", StringComparison.OrdinalIgnoreCase))
        ? "rollback-all"
        : args.Any(arg => arg.Equals("--rollback", StringComparison.OrdinalIgnoreCase))
            ? "rollback"
            : null;

if (migrationAction is not null)
{
    await using var scope = app.Services.CreateAsyncScope();
    var migrator = scope.ServiceProvider.GetRequiredService<IDatabaseMigrator>();

    switch (migrationAction)
    {
        case "migrate":
            await migrator.MigrateAsync(CancellationToken.None);
            break;
        case "rollback-all":
            await migrator.RollbackAsync(null, CancellationToken.None);
            break;
        default:
            await migrator.RollbackAsync(1, CancellationToken.None);
            break;
    }

    Log.CloseAndFlush();
    return;
}

app.UseApiPipeline();
await app.RunAsync();

public static class ApiPipeline
{
    public static WebApplication UseApiPipeline(this WebApplication app)
    {
        var httpOptions = app.Configuration.GetSection(HttpOptions.SectionName).Get<HttpOptions>() ?? new HttpOptions();
        var swaggerOptions = app.Configuration.GetSection(SwaggerOptions.SectionName).Get<SwaggerOptions>() ?? new SwaggerOptions();

        if (httpOptions.TrustForwardedHeaders)
        {
            var forwardedHeaders = new ForwardedHeadersOptions
            {
                ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
            };

            forwardedHeaders.KnownNetworks.Clear();
            forwardedHeaders.KnownProxies.Clear();

            app.UseForwardedHeaders(forwardedHeaders);
        }

        app.UseMiddleware<CorrelationIdMiddleware>();

        // Логирование запроса должно быть снаружи ExceptionHandlingMiddleware:
        // иначе Serilog фиксирует 500 и стектрейс до преобразования в 400/ProblemDetails.
        app.UseSerilogRequestLogging(options =>
        {
            options.EnrichDiagnosticContext = (diagnostics, httpContext) =>
            {
                diagnostics.Set("CorrelationId", httpContext.TraceIdentifier);
                diagnostics.Set("RequestMethod", httpContext.Request.Method);
                diagnostics.Set("RequestPath", httpContext.Request.Path.Value);
            };
        });

        app.UseMiddleware<ExceptionHandlingMiddleware>();
        app.UseMiddleware<SecurityHeadersMiddleware>();

        if (httpOptions.UseHttpsRedirection)
        {
            app.UseHttpsRedirection();
        }

        if (httpOptions.UseHsts && !app.Environment.IsDevelopment())
        {
            app.UseHsts();
        }

        if (swaggerOptions.Enabled)
        {
            app.UseSwagger();
            app.UseSwaggerUI(ui =>
            {
                ui.SwaggerEndpoint("/swagger/v1/swagger.json", "Grasp API v1");
                ui.DisplayRequestDuration();
            });
        }

        app.UseCors();
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapControllers();

        app.MapHub<Grasp.Api.Realtime.SyncHub>("/hubs/sync");

        app.MapHealthChecks("/health/live", new HealthCheckOptions
        {
            Predicate = _ => false
        });

        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains("ready")
        });

        return app;
    }
}

public partial class Program;
