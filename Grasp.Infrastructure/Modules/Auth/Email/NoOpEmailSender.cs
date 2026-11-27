using Grasp.Application.Modules.Auth.Abstractions;
using Microsoft.Extensions.Logging;

namespace Grasp.Infrastructure.Modules.Auth.Email;

/// <summary>
/// Заглушка отправки писем: пишет факт отправки без токена и без полного адреса.
/// В проде заменяется реализацией SMTP/провайдера через тот же интерфейс.
/// </summary>
internal sealed class NoOpEmailSender : IEmailSender
{
    private readonly ILogger<NoOpEmailSender> _logger;

    public NoOpEmailSender(ILogger<NoOpEmailSender> logger)
    {
        _logger = logger;
    }

    public Task SendEmailConfirmationAsync(string email, string token, CancellationToken cancellationToken)
    {
        _logger.LogInformation("NoOp: email confirmation message suppressed for {MaskedEmail}", Mask(email));
        return Task.CompletedTask;
    }

    public Task SendPasswordResetAsync(string email, string token, CancellationToken cancellationToken)
    {
        _logger.LogInformation("NoOp: password reset message suppressed for {MaskedEmail}", Mask(email));
        return Task.CompletedTask;
    }

    private static string Mask(string email)
    {
        var atIndex = email.IndexOf('@', StringComparison.Ordinal);
        if (atIndex <= 1)
        {
            return "***";
        }

        return $"{email[0]}***{email[atIndex..]}";
    }
}
