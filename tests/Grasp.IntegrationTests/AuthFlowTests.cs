using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Grasp.Application.Modules.Auth.Dtos;
using Grasp.Application.Modules.Users.Dtos;
using Grasp.IntegrationTests.Infrastructure;
using FluentAssertions;

namespace Grasp.IntegrationTests;

[Collection(AuthApiCollection.CollectionName)]
public sealed class AuthFlowTests
{
    private const string Password = "StrongPass123";
    private const string NewPassword = "NewStrongPass456";

    private readonly AuthApiFixture _fixture;

    public AuthFlowTests(AuthApiFixture fixture)
    {
        _fixture = fixture;
    }

    private HttpClient Client => _fixture.Client;

    [Fact]
    public async Task Register_confirm_login_and_profile_work_end_to_end()
    {
        var (email, password) = await RegisterAndConfirmAsync();

        var auth = await LoginAsync(email, password);
        auth.AccessToken.Should().NotBeNullOrWhiteSpace();
        auth.RefreshToken.Should().NotBeNullOrWhiteSpace();
        auth.ExpiresInSeconds.Should().BeGreaterThan(0);

        var profile = await GetProfileAsync(auth.AccessToken);
        profile.Email.Should().Be(email);
        profile.Roles.Should().Contain("user");
        profile.EmailConfirmed.Should().BeTrue();
    }

    [Fact]
    public async Task Login_before_email_confirmation_is_forbidden()
    {
        var email = UniqueEmail();

        var register = await Client.PostAsJsonAsync("/api/v1/auth/register", new { email, password = Password });
        register.StatusCode.Should().Be(HttpStatusCode.Created);

        var login = await Client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password });

        login.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var body = await login.Content.ReadAsStringAsync();
        body.Should().Contain("auth.email_not_confirmed");
    }

    [Fact]
    public async Task Refresh_token_rotation_rejects_reuse_and_revokes_sessions()
    {
        var (email, password) = await RegisterAndConfirmAsync();
        var auth = await LoginAsync(email, password);

        var firstRefresh = await Client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = auth.RefreshToken });
        firstRefresh.StatusCode.Should().Be(HttpStatusCode.OK);
        var rotated = await firstRefresh.Content.ReadFromJsonAsync<AuthResponse>();
        rotated!.RefreshToken.Should().NotBe(auth.RefreshToken);

        // Повторное использование старого токена — признак кражи.
        var reuse = await Client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = auth.RefreshToken });
        reuse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await reuse.Content.ReadAsStringAsync()).Should().Contain("auth.refresh_reuse_detected");

        // После инцидента отозваны все сессии, включая только что выданную.
        var afterReuse = await Client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = rotated.RefreshToken });
        afterReuse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Account_is_locked_after_configured_number_of_failures()
    {
        var (email, password) = await RegisterAndConfirmAsync();

        for (var attempt = 1; attempt <= 2; attempt++)
        {
            var failed = await Client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "WrongPass123" });
            failed.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        var third = await Client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "WrongPass123" });
        third.StatusCode.Should().Be(HttpStatusCode.Locked);

        var withCorrectPassword = await Client.PostAsJsonAsync("/api/v1/auth/login", new { email, password });
        withCorrectPassword.StatusCode.Should().Be(HttpStatusCode.Locked);
    }

    [Fact]
    public async Task Change_password_revokes_existing_sessions()
    {
        var (email, password) = await RegisterAndConfirmAsync();
        var auth = await LoginAsync(email, password);

        var change = await SendAuthorizedAsync(
            HttpMethod.Post,
            "/api/v1/auth/change-password",
            new { currentPassword = password, newPassword = NewPassword },
            auth.AccessToken);

        change.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var refreshWithOldToken = await Client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = auth.RefreshToken });
        refreshWithOldToken.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var loginWithOldPassword = await Client.PostAsJsonAsync("/api/v1/auth/login", new { email, password });
        loginWithOldPassword.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var loginWithNewPassword = await LoginAsync(email, NewPassword);
        loginWithNewPassword.AccessToken.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Password_reset_flow_replaces_password_and_revokes_sessions()
    {
        var (email, password) = await RegisterAndConfirmAsync();
        var auth = await LoginAsync(email, password);

        var forgot = await Client.PostAsJsonAsync("/api/v1/auth/forgot-password", new { email });
        forgot.StatusCode.Should().Be(HttpStatusCode.Accepted);

        var resetToken = _fixture.EmailSender.GetResetToken(email);
        resetToken.Should().NotBeNullOrWhiteSpace();

        var reset = await Client.PostAsJsonAsync("/api/v1/auth/reset-password", new
        {
            email,
            token = resetToken,
            newPassword = NewPassword
        });
        reset.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var oldRefresh = await Client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = auth.RefreshToken });
        oldRefresh.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var oldPasswordLogin = await Client.PostAsJsonAsync("/api/v1/auth/login", new { email, password });
        oldPasswordLogin.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        await LoginAsync(email, NewPassword);
    }

    [Fact]
    public async Task Protected_endpoint_returns_problem_details_without_token()
    {
        var response = await Client.GetAsync("/api/v1/users/me");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        (await response.Content.ReadAsStringAsync()).Should().Contain("auth.unauthenticated");
    }

    [Fact]
    public async Task Admin_permissions_are_required_for_user_management()
    {
        var (email, password) = await RegisterAndConfirmAsync();
        var regularAuth = await LoginAsync(email, password);

        var forbidden = await SendAuthorizedAsync(HttpMethod.Get, "/api/v1/users?page=1&pageSize=5", null, regularAuth.AccessToken);
        forbidden.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        await _fixture.AssignAdminRoleAsync(email);
        var adminAuth = await LoginAsync(email, password);

        var allowed = await SendAuthorizedAsync(HttpMethod.Get, "/api/v1/users?page=1&pageSize=5", null, adminAuth.AccessToken);
        allowed.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Security_headers_and_health_checks_are_configured()
    {
        var response = await Client.GetAsync("/health/ready");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.GetValues("X-Content-Type-Options").Should().Contain("nosniff");
        response.Headers.GetValues("X-Frame-Options").Should().Contain("DENY");

        var apiResponse = await Client.GetAsync("/api/v1/users/me");
        apiResponse.Headers.CacheControl!.NoStore.Should().BeTrue();
    }

    private static string UniqueEmail() => $"user-{Guid.NewGuid():N}@example.com";

    private async Task<(string Email, string Password)> RegisterAndConfirmAsync()
    {
        var email = UniqueEmail();

        var register = await Client.PostAsJsonAsync("/api/v1/auth/register", new { email, password = Password });
        register.StatusCode.Should().Be(HttpStatusCode.Created);

        var confirmationToken = _fixture.EmailSender.GetConfirmationToken(email);
        confirmationToken.Should().NotBeNullOrWhiteSpace();

        var confirm = await Client.PostAsJsonAsync("/api/v1/auth/confirm-email", new { email, token = confirmationToken });
        confirm.StatusCode.Should().Be(HttpStatusCode.NoContent);

        return (email, Password);
    }

    private async Task<AuthResponse> LoginAsync(string email, string password)
    {
        var login = await Client.PostAsJsonAsync("/api/v1/auth/login", new { email, password });
        login.StatusCode.Should().Be(HttpStatusCode.OK);

        var auth = await login.Content.ReadFromJsonAsync<AuthResponse>();
        auth.Should().NotBeNull();
        return auth!;
    }

    private async Task<UserProfileDto> GetProfileAsync(string accessToken)
    {
        var response = await SendAuthorizedAsync(HttpMethod.Get, "/api/v1/users/me", null, accessToken);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var profile = await response.Content.ReadFromJsonAsync<UserProfileDto>();
        profile.Should().NotBeNull();
        return profile!;
    }

    private async Task<HttpResponseMessage> SendAuthorizedAsync(
        HttpMethod method,
        string path,
        object? body,
        string accessToken)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await Client.SendAsync(request);
    }
}
