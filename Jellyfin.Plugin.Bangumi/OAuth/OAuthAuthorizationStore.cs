using System;
using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace Jellyfin.Plugin.Bangumi.OAuth;

public sealed class OAuthAuthorizationStore
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
    private readonly ConcurrentDictionary<string, OAuthAuthorization> _states = new();
    private readonly Func<DateTimeOffset> _utcNow;

    public OAuthAuthorizationStore() : this(() => DateTimeOffset.UtcNow)
    {
    }

    internal OAuthAuthorizationStore(Func<DateTimeOffset> utcNow)
    {
        _utcNow = utcNow;
    }

    public OAuthAuthorization Create(Guid userId, string callbackUrl, string serverUrl, string? clientId = null)
    {
        RemoveExpired();
        var state = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        var authorization = new OAuthAuthorization(state, userId, callbackUrl, serverUrl, clientId, _utcNow().Add(Lifetime));
        _states[state] = authorization;
        return authorization;
    }

    internal OAuthAuthorization? ConsumeRelay(string state, Guid userId)
    {
        if (string.IsNullOrEmpty(state) || !_states.TryGetValue(state, out var pending)
            || pending.UserId != userId || pending.CallbackUrl != OAuthApplication.PublicCallbackUrl)
            return null;
        return Consume(state);
    }

    public OAuthAuthorization? Consume(string state)
    {
        if (string.IsNullOrEmpty(state) || !_states.TryRemove(state, out var authorization) || authorization.ExpiresAt <= _utcNow())
            return null;
        return authorization;
    }

    private void RemoveExpired()
    {
        foreach (var entry in _states)
            if (entry.Value.ExpiresAt <= _utcNow())
                _states.TryRemove(entry.Key, out _);
    }
}

public sealed record OAuthAuthorization(
    string State,
    Guid UserId,
    string CallbackUrl,
    string ServerUrl,
    string? ClientId,
    DateTimeOffset ExpiresAt);
