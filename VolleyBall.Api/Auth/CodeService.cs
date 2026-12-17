using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using VolleyBall.Api.Services;

namespace VolleyBall.Api.Auth;

/// <summary>
/// One-time log-in codes. A code lasts 5 minutes and allows 5 tries. A new code for the same
/// number can be asked for after 30 seconds. Codes are kept in memory only: a restart of the API
/// cancels the ones not used yet, and people simply ask for a new one.
/// </summary>
public class CodeService(IOptions<AuthOptions> options, ISmsSender sms, TimeProvider clock)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan ResendAfter = TimeSpan.FromSeconds(30);
    public const int MaxTries = 5;

    private sealed record Pending(byte[] Hash, DateTimeOffset Sent, int TriesLeft);

    private readonly ConcurrentDictionary<string, Pending> _pending = new();

    public async Task SendAsync(string phone, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (_pending.TryGetValue(phone, out var last) && now - last.Sent < ResendAfter)
            throw new AppException("A code was just sent. Wait half a minute before asking for another.", StatusCodes.Status429TooManyRequests);

        var test = options.Value.TestCodes.GetValueOrDefault(phone);
        var code = test ?? RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        _pending[phone] = new Pending(Hash(phone, code), now, MaxTries);
        if (test is null)
        {
            try
            {
                await sms.SendAsync(phone, $"{code} is your volleyball app log-in code.", ct);
            }
            catch
            {
                _pending.TryRemove(phone, out _);
                throw;
            }
        }
    }

    /// <summary>Checks the code. A right code can be used once.</summary>
    public void Verify(string phone, string code)
    {
        if (!_pending.TryGetValue(phone, out var p) || clock.GetUtcNow() - p.Sent > Lifetime)
        {
            _pending.TryRemove(phone, out _);
            throw new AppException("That code has expired. Send a new one.");
        }
        if (CryptographicOperations.FixedTimeEquals(p.Hash, Hash(phone, code.Trim())))
        {
            _pending.TryRemove(phone, out _);
            return;
        }
        if (p.TriesLeft <= 1)
        {
            _pending.TryRemove(phone, out _);
            throw new AppException("Too many tries. Send a new code.", StatusCodes.Status429TooManyRequests);
        }
        _pending[phone] = p with { TriesLeft = p.TriesLeft - 1 };
        throw new AppException("That code is not right. Check the SMS.");
    }

    private static byte[] Hash(string phone, string code) => SHA256.HashData(Encoding.UTF8.GetBytes(phone + ":" + code));
}
