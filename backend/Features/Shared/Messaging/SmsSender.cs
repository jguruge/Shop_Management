namespace ShopManagement.Api.Features.Shared.Messaging;

public interface ISmsSender
{
    // Returns a short status for ReminderLog: "Sent", "Logged" or "Failed: ..."
    Task<string> SendAsync(string mobile, string message, CancellationToken ct = default);
}

// Default when no gateway is configured: writes the message to the log only
public class LogOnlySmsSender(ILogger<LogOnlySmsSender> logger) : ISmsSender
{
    public Task<string> SendAsync(string mobile, string message, CancellationToken ct = default)
    {
        logger.LogInformation("SMS (not sent, no gateway configured) to {Mobile}: {Message}", mobile, message);
        return Task.FromResult("Logged");
    }
}

// Notify.lk gateway (Sms__Provider=NotifyLk, Sms__UserId, Sms__ApiKey, Sms__SenderId)
public class NotifyLkSmsSender(HttpClient http, IConfiguration configuration, ILogger<NotifyLkSmsSender> logger) : ISmsSender
{
    public async Task<string> SendAsync(string mobile, string message, CancellationToken ct = default)
    {
        var to = NormalizeMobile(mobile);
        var url = "https://app.notify.lk/api/v1/send" +
                  $"?user_id={Uri.EscapeDataString(configuration["Sms:UserId"] ?? "")}" +
                  $"&api_key={Uri.EscapeDataString(configuration["Sms:ApiKey"] ?? "")}" +
                  $"&sender_id={Uri.EscapeDataString(configuration["Sms:SenderId"] ?? "NotifyDEMO")}" +
                  $"&to={to}&message={Uri.EscapeDataString(message)}" +
                  (message.Any(c => c > 127) ? "&type=unicode" : "");
        try
        {
            var response = await http.GetAsync(url, ct);
            return response.IsSuccessStatusCode ? "Sent" : $"Failed: HTTP {(int)response.StatusCode}";
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "SMS send failed");
            return "Failed: " + ex.Message;
        }
    }

    // 0771234567 → 94771234567
    public static string NormalizeMobile(string mobile)
    {
        var digits = new string(mobile.Where(char.IsDigit).ToArray());
        return digits.StartsWith('0') ? "94" + digits[1..] : digits;
    }
}
