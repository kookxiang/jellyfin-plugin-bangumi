using System;
using System.IO;
using System.Text.Json;

namespace Jellyfin.Plugin.Bangumi.OAuth;

// Kept alongside the token store, outside the host's browser-readable plugin configuration.
internal sealed class OAuthApplicationStore(string directory)
{
    private readonly string _path = Path.Combine(directory, "Jellyfin.Plugin.Bangumi.OAuthApp.dat");
    private static readonly object FileLock = new();

    internal OAuthApplication? Read()
    {
        lock (FileLock)
            return File.Exists(_path)
                ? JsonSerializer.Deserialize<OAuthApplication>(File.ReadAllText(_path))
                    ?? throw new InvalidDataException("Invalid OAuth application settings.")
                : null;
    }

    internal void Update(string? action, string? clientId, string? clientSecret, string? prefix)
    {
        lock (FileLock)
        {
            if (action is "keep" or "clear" && string.IsNullOrEmpty(clientId) && string.IsNullOrEmpty(clientSecret))
            {
                if (action == "clear" && File.Exists(_path)) File.Delete(_path);
                return;
            }

            if (action != "replace" || string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
                throw new ArgumentException("替换应用时必须同时填写 App ID 和 Client Secret。");

            var app = new OAuthApplication(clientId.Trim(), clientSecret.Trim(), Read()?.CallbackUrl ?? OAuthApplication.CallbackFor(prefix));
            Directory.CreateDirectory(directory);
            var temporary = _path + ".tmp";
            try
            {
                File.WriteAllText(temporary, JsonSerializer.Serialize(app));
                File.Move(temporary, _path, true);
            }
            finally
            {
                File.Delete(temporary);
            }
        }
    }

    // A missing client ID identifies the built-in app, including bindings from earlier versions.
    internal OAuthApplication? Resolve(string? clientId, string? callbackUrl)
    {
        if (clientId == null) return OAuthApplication.BuiltIn;
        var current = Read();
        if (current?.ClientId != clientId) return null;
        return current.CallbackUrl == callbackUrl || (current.UsesPublicCallback && callbackUrl == OAuthApplication.PublicCallbackUrl)
            ? current
            : null;
    }
}
