using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace TelegramLeadHunter.Services;

public sealed class DeduplicationService
{
    private readonly ConcurrentDictionary<string, DateTimeOffset> _seen = new(StringComparer.Ordinal);

    public bool IsDuplicate(string message)
    {
        var key = Key(message);
        var now = DateTimeOffset.UtcNow;
        if (!_seen.TryGetValue(key, out var expiresAt))
            return false;
        if (expiresAt > now)
            return true;
        _seen.TryRemove(key, out _);
        return false;
    }

    public bool TryAdd(string message, TimeSpan ttl)
    {
        var key = Key(message);
        var now = DateTimeOffset.UtcNow;
        foreach (var stale in _seen.Where(pair => pair.Value <= now).Select(pair => pair.Key).ToArray())
            _seen.TryRemove(stale, out _);

        while (true)
        {
            if (!_seen.TryGetValue(key, out var expiresAt))
                return _seen.TryAdd(key, now.Add(ttl));
            if (expiresAt > now)
                return false;
            if (_seen.TryUpdate(key, now.Add(ttl), expiresAt))
                return true;
        }
    }

    private static string Key(string message) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(LeadScoringService.Normalize(message))));
}
