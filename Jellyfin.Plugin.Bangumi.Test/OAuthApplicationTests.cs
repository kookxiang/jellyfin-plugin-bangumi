using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Bangumi.OAuth;
using Jellyfin.Plugin.Bangumi.Test.Mock;
using Jellyfin.Plugin.Bangumi.Test.Util;
using MediaBrowser.Common.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Jellyfin.Plugin.Bangumi.Test;

[TestClass]
public class OAuthApplicationTests
{
    private const string Prefix = "https://media.example/jellyfin/";
    private const string Callback = Prefix + "Plugins/Bangumi/OAuth";
    private readonly MockedApplicationPaths _paths = new(FakePath.Create(Guid.NewGuid().ToString("N")));
    private readonly string _secret = Guid.NewGuid().ToString("N");

    [TestMethod]
    public void AdministratorSettings_KeepReplaceClearAndReadBackOnlyPublicFields()
    {
        var store = new OAuthStore(_paths);
        var controller = new OAuthController(null!, store, new OAuthAuthorizationStore(), null!, null!);
        foreach (var method in new[] { nameof(controller.Application), nameof(controller.UpdateApplication) })
            Assert.AreEqual(Policies.RequiresElevation, ((AuthorizeAttribute)Attribute.GetCustomAttribute(
                typeof(OAuthController).GetMethod(method)!, typeof(AuthorizeAttribute))!).Policy);

        var request = new OAuthApplicationUpdate { Action = "replace", Prefix = Prefix, ClientId = "instance" };
        Assert.IsInstanceOfType(controller.UpdateApplication(request), typeof(BadRequestObjectResult));
        request.ClientSecret = _secret;
        Assert.IsInstanceOfType(controller.UpdateApplication(request), typeof(NoContentResult));
        var readBack = (OkObjectResult)controller.Application("http://other.example");
        var status = JsonSerializer.SerializeToElement(readBack.Value);
        CollectionAssert.AreEquivalent(new[] { "clientId", "callbackUrl" }, status.EnumerateObject().Select(p => p.Name).ToArray());
        Assert.AreEqual(Callback, status.GetProperty("callbackUrl").GetString());

        var applications = new OAuthStore(_paths).Applications;
        applications.Update("keep", null, null, null);
        Assert.ThrowsException<ArgumentException>(() => applications.Update("clear", "unexpected", null, null));
        Assert.ThrowsException<ArgumentException>(() => applications.Update("replace", null, _secret, Prefix));
        Assert.AreEqual("instance", applications.Read()!.ClientId);
        applications.Update("clear", null, null, null);
        applications.Update("clear", null, null, null);
        Assert.IsNull(applications.Read());
    }

    [TestMethod]
    public async Task CustomApp_UsesRegisteredCallbackThroughCodeExchangeAndRefreshAfterRestart()
    {
        var tokens = new OAuthStore(_paths);
        tokens.Applications.Update("replace", "app+1", _secret, Prefix);
        var app = tokens.Applications.Read()!;
        var states = new OAuthAuthorizationStore();
        var userId = Guid.NewGuid();
        var launch = app.Authorize(states, userId, "http://lan.example/alias");
        Assert.IsFalse(launch.Relay);
        var url = new Uri(launch.Url);
        var query = QueryHelpers.ParseQuery(url.Query);
        Assert.AreEqual("app+1", query["client_id"].ToString());
        Assert.AreEqual(Callback, query["redirect_uri"].ToString());
        Assert.IsFalse(url.AbsoluteUri.Contains(_secret));
        var session = states.Consume(query["state"].ToString())!;
        Assert.AreEqual(userId, session.UserId);
        var endpoint = new TokenEndpoint("app+1", _secret, Callback);
        using var client = new HttpClient(endpoint);
        var user = await tokens.Applications.Resolve(session.ClientId, session.CallbackUrl)!.ExchangeCode(client, session, "code");
        tokens.Set(userId, user);
        tokens.Save();

        var reloaded = new OAuthStore(_paths);
        user = reloaded.GetStored(userId)!;
        await user.Refresh(client, reloaded.Applications);
        CollectionAssert.AreEqual(new[] { "authorization_code", "refresh_token" }, endpoint.Grants);
        Assert.AreEqual("access2", user.AccessToken);

        reloaded.Applications.Update("replace", "other", Guid.NewGuid().ToString("N"), Prefix);
        Assert.IsNull(reloaded.Applications.Resolve(session.ClientId, session.CallbackUrl));
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => user.Refresh(client, reloaded.Applications));
        reloaded.Applications.Update("clear", null, null, null);
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => user.Refresh(client, reloaded.Applications));
        Assert.AreEqual(2, endpoint.Grants.Count);
        Assert.AreEqual("access2", user.AccessToken);
        Assert.AreEqual("app+1", reloaded.GetStored(userId)!.OAuthClientId);
    }

    [TestMethod]
    public async Task ConfiguredDefaultAppId_UsesPublicCallbackAndConfiguredCredentials()
    {
        var store = new OAuthStore(_paths);
        store.Applications.Update("replace", OAuthController.ApplicationId, _secret, Prefix);
        var states = new OAuthAuthorizationStore();
        var userId = Guid.NewGuid();
        var launch = store.Applications.Read()!.Authorize(states, userId, Prefix);
        Assert.IsTrue(launch.Relay);
        Assert.AreEqual(OAuthApplication.PublicCallbackUrl, launch.CallbackUrl);

        var session = states.ConsumeRelay(launch.State, userId)!;
        using var client = new HttpClient(new TokenEndpoint(OAuthController.ApplicationId, _secret, launch.CallbackUrl));
        var app = store.Applications.Resolve(session.ClientId, session.CallbackUrl)!;
        var binding = await app.ExchangeCode(client, session, "code");
        await binding.Refresh(client, store.Applications);
        Assert.AreEqual("access2", binding.AccessToken);
    }

    [TestMethod]
    public async Task BuiltInAndLegacyBindings_IgnoreNewAppAndPersonalTokensNeverRefresh()
    {
        var store = new OAuthStore(_paths);
        var states = new OAuthAuthorizationStore();
        var userId = Guid.NewGuid();
        var launch = OAuthApplication.BuiltIn.Authorize(states, userId, Prefix);
        var launchUrl = new Uri(launch.Url);
        var fragment = QueryHelpers.ParseQuery(launchUrl.Fragment[1..]);
        var query = QueryHelpers.ParseQuery(new Uri(fragment["authorize"].ToString()).Query);
        Assert.IsTrue(launch.Relay);
        Assert.AreEqual(OAuthApplication.PublicCallbackUrl, launchUrl.GetLeftPart(UriPartial.Path));
        Assert.AreEqual(launch.CallbackUrl, query["redirect_uri"].ToString());
        Assert.AreEqual(launch.State, query["state"].ToString());
        Assert.AreEqual(Prefix, fragment["server"].ToString());
        Assert.IsNull(states.ConsumeRelay(launch.State, Guid.NewGuid()));
        var session = states.ConsumeRelay(launch.State, userId)!;
        Assert.IsNull(states.ConsumeRelay(launch.State, userId));
        store.Applications.Update("replace", "other", _secret, Prefix);

        var app = store.Applications.Resolve(session.ClientId, session.CallbackUrl)!;
        var endpoint = new TokenEndpoint(OAuthController.ApplicationId, OAuthController.ApplicationSecret, OAuthApplication.PublicCallbackUrl);
        using var client = new HttpClient(endpoint);
        var binding = await app.ExchangeCode(client, session, "code");
        await binding.Refresh(client, store.Applications);
        CollectionAssert.AreEqual(new[] { "authorization_code", "refresh_token" }, endpoint.Grants);

        var legacy = JsonSerializer.Deserialize<OAuthUser>("""{"refresh_token":"renew"}""")!;
        var legacyEndpoint = new TokenEndpoint(OAuthController.ApplicationId, OAuthController.ApplicationSecret, OAuthApplication.PublicCallbackUrl);
        using var legacyClient = new HttpClient(legacyEndpoint);
        await legacy.Refresh(legacyClient, store.Applications);
        legacy.OAuthRedirectUri = Callback;
        await legacy.Refresh(legacyClient, store.Applications);
        var personal = new OAuthUser { AccessToken = "personal" };
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => personal.Refresh(legacyClient, store.Applications));
        Assert.AreEqual(2, legacyEndpoint.Grants.Count);
        Assert.AreEqual("personal", personal.AccessToken);
    }

    private sealed class TokenEndpoint(string id, string secret, string? callback) : HttpMessageHandler
    {
        public List<string> Grants { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.AreEqual(HttpMethod.Post, request.Method);
            Assert.AreEqual("/oauth/access_token", request.RequestUri!.AbsolutePath);
            Assert.AreEqual("", request.RequestUri.Query);
            var fields = QueryHelpers.ParseQuery(await request.Content!.ReadAsStringAsync(cancellationToken));
            Assert.AreEqual(id, fields["client_id"].ToString());
            Assert.IsTrue(fields["client_secret"].ToString() == secret);
            if (callback == null) Assert.IsFalse(fields.ContainsKey("redirect_uri"));
            else Assert.AreEqual(callback, fields["redirect_uri"].ToString());
            var grant = fields["grant_type"].ToString();
            Assert.AreEqual(grant == "authorization_code" ? "code" : "renew",
                fields[grant == "authorization_code" ? "code" : "refresh_token"].ToString());
            Grants.Add(grant);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(new { access_token = $"access{Grants.Count}", refresh_token = "renew", expires_in = 3600 }))
            };
        }
    }
}
