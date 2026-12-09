using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using MediaBrowser.Common.Extensions;
using MediaBrowser.Controller.Net;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Services;

namespace Jellyfin.Plugin.Bangumi.OAuth;

public class AuthState
{
    public bool applicationChanged { get; set; }
    public object? id { get; set; }
    public object? effective { get; set; }
    public object? expire { get; set; }
    public object? avatar { get; set; }
    public object? nickname { get; set; }
    public object? url { get; set; }
}

[Route("/Bangumi/OAuthState", "GET")]
public class OAuthState : IReturn<AuthState>
{
}

[Route("/Bangumi/RefreshOAuthToken", "POST")]
public class RefreshOAuthToken : IReturnVoid
{
}

[Route("/Bangumi/OAuth", "DELETE")]
public class DeAuth : IReturnVoid
{
}

[Route("/Bangumi/OAuth/Authorization", "POST")]
public class CreateAuthorization : IReturn<object>
{
    public string prefix { get; set; } = string.Empty;
}

[Route("/Bangumi/OAuth/Complete", "POST")]
public class CompleteAuthorization : IReturnVoid
{
    public string code { get; set; } = string.Empty;
    public string state { get; set; } = string.Empty;
}

[Route("/Bangumi/OAuth", "GET")]
public class OAuth : IReturnVoid
{
    public string code { get; set; } = string.Empty;
    public string state { get; set; } = string.Empty;
}

[Authenticated]
public class OAuthController(BangumiApi api, OAuthStore store, ISessionContext sessionContext)
    : IService, IRequiresRequest
{
    protected internal const string ApplicationId = "bgm16185f43c213d11c9";
    protected internal const string ApplicationSecret = "1b28040afd28882aecf23dcdd86be9f7";

    internal static readonly OAuthAuthorizationStore Authorizations = new();

    public IRequest Request { get; set; } = null!;

    public async Task<object?> Get(OAuthState oAuthState)
    {
        var user = sessionContext.GetUser(Request) ?? throw new ResourceNotFoundException();
        store.Load();
        var info = store.Get(user.Id);
        if (info == null)
        {
            return "null";
        }

        if (string.IsNullOrEmpty(info.Avatar))
        {
            await info.GetProfile(api);
            store.Save();
        }

        return new AuthState
        {
            applicationChanged = store.Applications.Resolve(info.OAuthClientId, info.OAuthRedirectUri) == null,
            id = info.UserId,
            effective = info.EffectiveTime,
            expire = info.ExpireTime,
            avatar = info.Avatar,
            nickname = info.NickName,
            url = info.ProfileUrl
        };
    }

    public async Task Post(RefreshOAuthToken refreshOAuthToken)
    {
        var user = await Task.Run(() => sessionContext.GetUser(Request)) ?? throw new ResourceNotFoundException();
        store.Load();
        var info = store.Get(user.Id) ?? throw new ResourceNotFoundException();
        await info.Refresh(api.GetHttpClient(), store.Applications);
        await info.GetProfile(api);
        store.Save();
    }

    public void Delete(DeAuth deAuth)
    {
        var user = sessionContext.GetUser(Request) ?? throw new ResourceNotFoundException();
        store.Load();
        store.Delete(user.Id);
        store.Save();
    }

    public object Post(CreateAuthorization request)
    {
        var user = sessionContext.GetUser(Request) ?? throw new UnauthorizedAccessException();
        var app = store.Applications.Read() ?? OAuthApplication.BuiltIn;
        var launch = app.Authorize(Authorizations, user.Id, request.prefix);
        return new { url = launch.Url, state = launch.State, callbackUrl = launch.CallbackUrl, relay = launch.Relay };
    }

    public async Task Post(CompleteAuthorization request)
    {
        var user = sessionContext.GetUser(Request) ?? throw new UnauthorizedAccessException();
        if (string.IsNullOrWhiteSpace(request.code) || string.IsNullOrWhiteSpace(request.state))
            throw new ArgumentException("缺少授权结果。");
        var authorization = Authorizations.ConsumeRelay(request.state, user.Id)
            ?? throw new ArgumentException("授权会话已失效，请重新授权。");
        var error = await ExchangeAuthorization(api, store, authorization, request.code);
        if (error != null) throw new ArgumentException(error);
    }

    internal static async Task<string?> ExchangeAuthorization(BangumiApi api, OAuthStore store, OAuthAuthorization authorization, string code)
    {
        var app = store.Applications.Resolve(authorization.ClientId, authorization.CallbackUrl);
        if (app == null) return "授权应用已更改，请重新授权。";
        try
        {
            var result = await app.ExchangeCode(api.GetHttpClient(), authorization, code);
            await result.GetProfile(api);
            store.Load();
            store.Set(authorization.UserId, result);
            store.Save();
            return null;
        }
        catch (HttpRequestException) { return "Bangumi 拒绝了授权码请求。"; }
        catch (JsonException) { return "Bangumi 返回了无效的授权响应。"; }
    }
}

[Unauthenticated]
public class OAuthCallbackController(BangumiApi api, OAuthStore store, IUserManager userManager) : IService, IRequiresRequest
{
    public IRequest Request { get; set; } = null!;

    private async Task MakeHtmlResp(string content)
    {
        var response = Request.Response;
        response.ContentType = "text/html";
        response.StatusCode = (int)HttpStatusCode.OK;

        var writer = response.OutputWriter;
        var bytes = Encoding.UTF8.GetBytes(content);
        await writer.WriteAsync(bytes);
        await response.CompleteAsync();
    }

    public async Task Get(OAuth oAuth)
    {
        var authorization = string.IsNullOrWhiteSpace(oAuth.code) ? null : OAuthController.Authorizations.Consume(oAuth.state);
        if (authorization == null || userManager.GetUserById(authorization.UserId) == null)
        {
            await MakeHtmlResp("授权会话已失效，请重新授权。");
            return;
        }
        var error = await OAuthController.ExchangeAuthorization(api, store, authorization, oAuth.code);
        if (error != null)
        {
            await MakeHtmlResp(error);
            return;
        }

        var origin = JsonSerializer.Serialize(new Uri(authorization.ServerUrl).GetLeftPart(UriPartial.Authority));
        await MakeHtmlResp($"授权成功，可以关闭此页面。<script>if(window.opener){{window.opener.postMessage('BANGUMI-OAUTH-COMPLETE',{origin});window.close()}}</script>");
    }
}
