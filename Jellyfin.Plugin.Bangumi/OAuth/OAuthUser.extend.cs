using System;
using System.Net.Http;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
#if EMBY
using MediaBrowser.Common.Net;
#endif

namespace Jellyfin.Plugin.Bangumi.OAuth;

public partial class OAuthUser
{
    public string? Avatar { get; set; }

    public string? NickName { get; set; }

    public string? ProfileUrl { get; set; }

    [JsonIgnore]
    public bool Expired => ExpireTime < DateTime.Now;

    public async Task GetProfile(BangumiApi api, CancellationToken cancellationToken = default)
    {
        var user = await api.GetAccountInfo(AccessToken, cancellationToken);
        if (user == null)
            return;
        Avatar = user.UserAvatar.Large;
        NickName = user.NickName;
        ProfileUrl = user.URL;
    }

    [JsonPropertyName("oauth_client_id")]
    public string? OAuthClientId { get; set; }

    [JsonPropertyName("oauth_redirect_uri")]
    public string? OAuthRedirectUri { get; set; }

    internal async Task Refresh(
#if EMBY
        IHttpClient httpClient,
#else
        HttpClient httpClient,
#endif
        OAuthApplicationStore applications,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(RefreshToken))
            throw new InvalidOperationException("此绑定没有续期令牌。");
        var application = applications.Resolve(OAuthClientId, OAuthRedirectUri)
            ?? throw new InvalidOperationException("原授权应用已更改，请重新授权。");
        var redirectUri = application.UsesPublicCallback ? OAuthApplication.PublicCallbackUrl : OAuthRedirectUri;
        var newUser = await application.RequestToken(httpClient, "refresh_token", RefreshToken, redirectUri, cancellationToken);
        AccessToken = newUser.AccessToken;
        RefreshToken = newUser.RefreshToken;
        ExpireTime = newUser.ExpireTime;
        EffectiveTime = newUser.EffectiveTime;
    }
}
