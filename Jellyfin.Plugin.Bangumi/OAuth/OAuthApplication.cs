using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
#if EMBY
using System.IO;
using System.Net;
using OAuthHttpClient = MediaBrowser.Common.Net.IHttpClient;
using HttpRequestOptions = MediaBrowser.Common.Net.HttpRequestOptions;
#else
using OAuthHttpClient = System.Net.Http.HttpClient;
#endif

namespace Jellyfin.Plugin.Bangumi.OAuth;

internal sealed class OAuthApplication(string clientId, string clientSecret, string? callbackUrl)
{
    internal const string PublicCallbackUrl = "https://jellyfin-plugin-bangumi.kookxiang.dev/oauth.html";
    internal static readonly OAuthApplication BuiltIn = new(OAuthController.ApplicationId, OAuthController.ApplicationSecret, PublicCallbackUrl);
    public string ClientId { get; } = clientId;
    public string ClientSecret { get; } = clientSecret;
    public string? CallbackUrl { get; } = callbackUrl;
    internal bool UsesPublicCallback => ClientId == OAuthController.ApplicationId;

    internal static string CallbackFor(string? prefix)
    {
        if (!Uri.TryCreate(prefix, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            throw new ArgumentException("服务器地址必须是无查询参数和片段的 HTTP(S) 地址。");
#if EMBY
        return uri.AbsoluteUri.TrimEnd('/') + "/Bangumi/OAuth";
#else
        return uri.AbsoluteUri.TrimEnd('/') + "/Plugins/Bangumi/OAuth";
#endif
    }

    internal OAuthLaunch Authorize(OAuthAuthorizationStore states, Guid userId, string prefix)
    {
        var instanceCallback = CallbackFor(prefix);
        var relay = UsesPublicCallback;
        var callbackUrl = relay ? PublicCallbackUrl : CallbackUrl ?? instanceCallback;
        var authorization = states.Create(userId, callbackUrl, prefix, ReferenceEquals(this, BuiltIn) ? null : ClientId);
        var url = $"{BangumiApi.BaseWebsiteUrl}/oauth/authorize?client_id={Uri.EscapeDataString(ClientId)}"
            + $"&redirect_uri={Uri.EscapeDataString(authorization.CallbackUrl)}&response_type=code&state={authorization.State}";
        if (relay)
        {
#if EMBY
            const string platform = "emby";
#else
            const string platform = "jellyfin";
#endif
            url = $"{PublicCallbackUrl}#authorize={Uri.EscapeDataString(url)}&server={Uri.EscapeDataString(prefix)}&platform={platform}";
        }
        return new OAuthLaunch(url, authorization.State, authorization.CallbackUrl, relay);
    }

    internal async Task<OAuthUser> ExchangeCode(OAuthHttpClient client, OAuthAuthorization session, string code)
    {
        var user = await RequestToken(client, "authorization_code", code, session.CallbackUrl);
        user.OAuthClientId = session.ClientId;
        user.OAuthRedirectUri = session.CallbackUrl;
        return user;
    }

    internal async Task<OAuthUser> RequestToken(OAuthHttpClient client, string grant, string value, string? redirectUri,
        CancellationToken cancellationToken = default)
    {
        var fields = new Dictionary<string, string>
        {
            ["grant_type"] = grant,
            ["client_id"] = ClientId,
            ["client_secret"] = ClientSecret,
            [grant == "authorization_code" ? "code" : "refresh_token"] = value
        };
        if (redirectUri != null) fields["redirect_uri"] = redirectUri;
        using var form = new FormUrlEncodedContent(fields);
        var endpoint = $"{BangumiApi.BaseWebsiteUrl}/oauth/access_token";
#if EMBY
        using var response = await client.SendAsync(new HttpRequestOptions
        {
            Url = endpoint, RequestHttpContent = form, ThrowOnErrorResponse = false, CancellationToken = cancellationToken
        }, "POST");
        if (response.StatusCode >= HttpStatusCode.MovedPermanently) throw new HttpRequestException("Bangumi 拒绝了令牌请求。");
        using var reader = new StreamReader(response.Content);
        var body = await reader.ReadToEndAsync();
#else
        using var response = await client.PostAsync(endpoint, form, cancellationToken);
        if (!response.IsSuccessStatusCode) throw new HttpRequestException("Bangumi 拒绝了令牌请求。");
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
#endif
        var user = JsonSerializer.Deserialize<OAuthUser>(body, Constants.JsonSerializerOptions);
        if (user == null || string.IsNullOrWhiteSpace(user.AccessToken) || string.IsNullOrWhiteSpace(user.RefreshToken))
            throw new JsonException("Bangumi 返回的令牌不完整。");
        user.EffectiveTime = DateTime.Now;
        return user;
    }
}

internal sealed record OAuthLaunch(string Url, string State, string CallbackUrl, bool Relay);
