namespace VolleyBall.Api.Auth;

/// <summary>
/// Sends the log-in code. To send real SMS, write a class for your provider (MSG91, Twilio, AWS
/// SNS, ...) that implements this, and register it in Program.cs in place of the ones here.
/// </summary>
public interface ISmsSender
{
    Task SendAsync(string phone, string message, CancellationToken ct);
}

/// <summary>Development: writes the code to the API's console instead of sending it.</summary>
public class LogSmsSender(ILogger<LogSmsSender> log) : ISmsSender
{
    public Task SendAsync(string phone, string message, CancellationToken ct)
    {
        log.LogWarning("SMS to {Phone}: {Message}", phone, message);
        return Task.CompletedTask;
    }
}

/// <summary>Used when no SMS provider is set up: only the test numbers can log in.</summary>
public class NoSmsSender : ISmsSender
{
    public Task SendAsync(string phone, string message, CancellationToken ct) =>
        throw new Services.AppException(
            "Log-in codes cannot be sent: SMS is not set up on the server yet.", StatusCodes.Status503ServiceUnavailable);
}
