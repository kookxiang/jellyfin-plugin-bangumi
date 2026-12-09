using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Jellyfin.Database.Implementations.Enums;
using MediaBrowser.Common.Api;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.Bangumi.OAuth;

[ApiController]
[Route("Plugins/Bangumi")]
public class OAuthController(
    BangumiApi api,
    OAuthStore store,
    OAuthAuthorizationStore authorizationStore,
    IAuthorizationContext authorizationContext,
    IUserManager userManager)
    : ControllerBase
{
    protected internal const string ApplicationId = "bgm16185f43c213d11c9";
    protected internal const string ApplicationSecret = "1b28040afd28882aecf23dcdd86be9f7";

    [HttpGet("OAuth/Application")]
    [Authorize(Policy = Policies.RequiresElevation)]
    public ActionResult Application([FromQuery] string prefix)
    {
        var app = store.Applications.Read();
        try
        {
            return Ok(new { clientId = app?.ClientId, callbackUrl = app?.CallbackUrl ?? OAuthApplication.CallbackFor(prefix) });
        }
        catch (ArgumentException) { return BadRequest(); }
    }

    [HttpPost("OAuth/Application")]
    [Authorize(Policy = Policies.RequiresElevation)]
    public ActionResult UpdateApplication([FromBody] OAuthApplicationUpdate request)
    {
        try
        {
            store.Applications.Update(request.Action, request.ClientId, request.ClientSecret, request.Prefix);
            return NoContent();
        }
        catch (ArgumentException e) { return BadRequest(e.Message); }
    }

    [HttpGet("OAuthState")]
    [Authorize]
    public async Task<Dictionary<string, object?>?> OAuthState([FromQuery] string? userId = null)
    {
        var targetUserId = await GetTargetUserId(userId);
        if (targetUserId == null)
            return null;
        store.Load();
        var info = store.GetStored(targetUserId.Value);
        if (info == null)
            return null;

        if (!info.Expired && string.IsNullOrEmpty(info.Avatar))
        {
            await info.GetProfile(api);
            store.Save();
        }

        var applicationChanged = store.Applications.Resolve(info.OAuthClientId, info.OAuthRedirectUri) == null;
        return new Dictionary<string, object?>
        {
            ["id"] = info.UserId,
            ["effective"] = info.EffectiveTime,
            ["expire"] = info.ExpireTime,
            ["avatar"] = info.Avatar,
            ["nickname"] = string.IsNullOrWhiteSpace(info.NickName) ? info.UserName : info.NickName,
            ["url"] = info.ProfileUrl,
            ["applicationChanged"] = applicationChanged,
            ["autoRefresh"] = !applicationChanged && !string.IsNullOrEmpty(info.RefreshToken),
            ["expired"] = info.Expired
        };
    }

    [HttpPost("RefreshOAuthToken")]
    [Authorize]
    public async Task<ActionResult> RefreshOAuthToken([FromQuery] string? userId = null)
    {
        var targetUserId = await GetTargetUserId(userId);
        if (targetUserId == null)
            return Forbid();
        store.Load();
        var info = store.GetStored(targetUserId.Value);
        if (info == null)
            return BadRequest();
        using var httpClient = api.GetHttpClient();
        await info.Refresh(httpClient, store.Applications);
        await info.GetProfile(api);
        store.Save();
        return Accepted();
    }

    [HttpDelete("OAuth")]
    [Authorize]
    public async Task<ActionResult> DeAuth([FromQuery] string? userId = null)
    {
        var targetUserId = await GetTargetUserId(userId);
        if (targetUserId == null)
            return Forbid();
        store.Load();
        store.Delete(targetUserId.Value);
        store.Save();
        return Accepted();
    }

    [HttpPost("OAuth/Authorization")]
    [Authorize]
    public async Task<ActionResult> CreateAuthorization(
        [FromForm(Name = "prefix")] string urlPrefix,
        [FromQuery] string? userId = null)
    {
        var targetUserId = await GetTargetUserId(userId);
        if (targetUserId == null) return BadRequest();
        try
        {
            var app = store.Applications.Read() ?? OAuthApplication.BuiltIn;
            var launch = app.Authorize(authorizationStore, targetUserId.Value, urlPrefix);
            return Ok(new { url = launch.Url, state = launch.State, callbackUrl = launch.CallbackUrl, relay = launch.Relay });
        }
        catch (ArgumentException) { return BadRequest(); }
    }

    [HttpGet("OAuth")]
    public async Task<object?> OAuthCallback(
        [FromQuery(Name = "code")] string code,
        [FromQuery(Name = "state")] string state)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(state))
            return BadRequest();
        var authorization = authorizationStore.Consume(state);
        if (authorization == null || userManager.GetUserById(authorization.UserId) == null)
            return BadRequest();

        var error = await CompleteAuthorization(authorization, code);
        if (error != null) return BadRequest(error);
        var targetOrigin = JsonSerializer.Serialize(new Uri(authorization.ServerUrl).GetLeftPart(UriPartial.Authority));
        return Content("""
            <!doctype html>
            <html lang="zh-CN">
            <head><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>Bangumi 授权成功</title></head>
            <body style="font-family: sans-serif; text-align: center; padding: 3rem 1rem">
            <h1>授权成功</h1><p>Bangumi 账号已经绑定，可以关闭此页面。</p>
            <script>if (window.opener) { window.opener.postMessage('BANGUMI-OAUTH-COMPLETE', TARGET_ORIGIN); window.close(); }</script>
            </body></html>
            """.Replace("TARGET_ORIGIN", targetOrigin, StringComparison.Ordinal), "text/html");
    }

    [HttpPost("OAuth/Complete")]
    [Authorize]
    public async Task<ActionResult> CompleteRelayAuthorization([FromForm] string code, [FromForm] string state)
    {
        var userId = await GetTargetUserId(null);
        if (userId == null) return Forbid();
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(state)) return BadRequest();
        var authorization = authorizationStore.ConsumeRelay(state, userId.Value);
        if (authorization == null) return BadRequest("授权会话已失效，请重新授权。");
        var error = await CompleteAuthorization(authorization, code);
        return error == null ? NoContent() : BadRequest(error);
    }

    private async Task<string?> CompleteAuthorization(OAuthAuthorization authorization, string code)
    {
        var app = store.Applications.Resolve(authorization.ClientId, authorization.CallbackUrl);
        if (app == null) return "授权应用已更改，请重新授权。";
        using var httpClient = api.GetHttpClient();
        OAuthUser result;
        try { result = await app.ExchangeCode(httpClient, authorization, code); }
        catch (HttpRequestException) { return "Bangumi 拒绝了授权码请求。"; }
        catch (JsonException) { return "Bangumi 返回了无效的授权响应。"; }
        await result.GetProfile(api);
        store.Load();
        store.Set(authorization.UserId, result);
        store.Save();
        return null;
    }

    [HttpPatch("AccessToken")]
    [Authorize]
    public async Task<ActionResult> SetAccessTokenManually(
        [FromForm(Name = "token")] string accessToken,
        [FromQuery] string? userId = null)
    {
        var targetUserId = await GetTargetUserId(userId);
        if (targetUserId == null)
            return Forbid();
        using var formData = new FormUrlEncodedContent([
            new KeyValuePair<string, string>("access_token", accessToken)
        ]);;
        using var httpClient = api.GetHttpClient();
        var response = await httpClient.PostAsync($"{BangumiApi.BaseWebsiteUrl}/oauth/token_status", formData);
        var responseBody = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
        {
            var error = JsonSerializer.Deserialize<OAuthError>(responseBody, Constants.JsonSerializerOptions);
            return Problem(error?.ErrorDescription);
        }

        var result = JsonSerializer.Deserialize<OAuthUser>(responseBody, Constants.JsonSerializerOptions)!;
        result.AccessToken = accessToken;
        result.EffectiveTime = DateTime.Now;
        result.RefreshToken = "";
        store.Load();
        store.Set(targetUserId.Value, result);
        store.Save();
        return Accepted();
    }

    private async Task<Guid?> GetTargetUserId(string? requestedUserId)
    {
        var authorizationInfo = await authorizationContext.GetAuthorizationInfo(Request);
        var currentUser = authorizationInfo.User;
        if (currentUser == null)
            return null;

        if (string.IsNullOrEmpty(requestedUserId))
            return currentUser.Id;

        if (!Guid.TryParse(requestedUserId, out var targetUserId)
            || userManager.GetUserById(targetUserId) == null)
            return null;

        if (targetUserId == currentUser.Id)
            return targetUserId;

        var isAdministrator = currentUser.Permissions.Any(permission =>
            permission.Kind == PermissionKind.IsAdministrator && permission.Value);
        return isAdministrator ? targetUserId : null;
    }
}

public sealed class OAuthApplicationUpdate
{
    public string? Action { get; set; }
    public string? ClientId { get; set; }
    public string? ClientSecret { get; set; }
    public string? Prefix { get; set; }
}
