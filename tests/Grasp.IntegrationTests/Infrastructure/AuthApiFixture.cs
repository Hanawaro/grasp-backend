using Grasp.Application.Modules.Auth.Abstractions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Grasp.IntegrationTests.Infrastructure;

public sealed class AuthApiFixture : IAsyncLifetime
{
    private readonly PostgresFixture _postgres = new();
    private AuthApiFactory? _factory;

    public CapturingEmailSender EmailSender { get; } = new();

    public HttpClient Client { get; private set; } = null!;

    public Task MigrateAgainAsync() => _postgres.MigrateAsync();

    public Task<int> GetAppliedMigrationsCountAsync() => _postgres.GetAppliedMigrationsCountAsync();

    public Task AssignAdminRoleAsync(string email) => _postgres.AssignAdminRoleAsync(email);

    public async Task InitializeAsync()
    {
        await _postgres.InitializeAsync();

        Environment.SetEnvironmentVariable("ConnectionStrings__Postgres", _postgres.ConnectionString);
        Environment.SetEnvironmentVariable("Jwt__SigningKey", "integration-tests-signing-key-32-chars!!");
        Environment.SetEnvironmentVariable("Jwt__Issuer", "grasp-tests");
        Environment.SetEnvironmentVariable("Jwt__Audience", "grasp-tests");
        Environment.SetEnvironmentVariable("Auth__PasswordHashWorkFactor", "4");
        Environment.SetEnvironmentVariable("Auth__MaxFailedLoginAttempts", "3");
        Environment.SetEnvironmentVariable("Auth__RequireConfirmedEmailForLogin", "true");
        Environment.SetEnvironmentVariable("RateLimiting__Enabled", "false");
        Environment.SetEnvironmentVariable("Http__UseHttpsRedirection", "false");
        Environment.SetEnvironmentVariable("Http__UseHsts", "false");
        Environment.SetEnvironmentVariable("Swagger__Enabled", "false");
        Environment.SetEnvironmentVariable("Serilog__MinimumLevel__Default", "Warning");

        _factory = new AuthApiFactory(EmailSender);
        Client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        var ping = await Client.GetAsync("/health/live");
        ping.EnsureSuccessStatusCode();
    }

    public async Task DisposeAsync()
    {
        Client.Dispose();

        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }

        await _postgres.DisposeAsync();
    }

    private sealed class AuthApiFactory : WebApplicationFactory<Program>
    {
        private readonly IEmailSender _emailSender;

        public AuthApiFactory(IEmailSender emailSender)
        {
            _emailSender = emailSender;
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("IntegrationTests");

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IEmailSender>();
                services.AddSingleton(_emailSender);
            });
        }
    }
}
