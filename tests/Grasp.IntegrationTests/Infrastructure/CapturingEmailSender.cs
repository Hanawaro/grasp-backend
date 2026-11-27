using System.Collections.Concurrent;
using Grasp.Application.Modules.Auth.Abstractions;

namespace Grasp.IntegrationTests.Infrastructure;

public sealed class CapturingEmailSender : IEmailSender
{
    private readonly ConcurrentDictionary<string, string> _confirmationTokens = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, string> _resetTokens = new(StringComparer.OrdinalIgnoreCase);

    public Task SendEmailConfirmationAsync(string email, string token, CancellationToken cancellationToken)
    {
        _confirmationTokens[email] = token;
        return Task.CompletedTask;
    }

    public Task SendPasswordResetAsync(string email, string token, CancellationToken cancellationToken)
    {
        _resetTokens[email] = token;
        return Task.CompletedTask;
    }

    public string? GetConfirmationToken(string email)
        => _confirmationTokens.TryGetValue(email, out var token) ? token : null;

    public string? GetResetToken(string email)
        => _resetTokens.TryGetValue(email, out var token) ? token : null;
}
