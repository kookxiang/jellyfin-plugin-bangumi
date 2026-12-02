using System;
using MediaBrowser.Controller.Net;
using MediaBrowser.Model.Services;

namespace Jellyfin.Plugin.Bangumi.OAuth;

[Route("/Bangumi/OAuth/Application", "GET")]
public class GetOAuthApplication : IReturn<object>
{
    public string prefix { get; set; } = "";
}

[Route("/Bangumi/OAuth/Application", "POST")]
public class UpdateOAuthApplication : IReturnVoid
{
    public string? prefix { get; set; }
    public string? action { get; set; }
    public string? clientId { get; set; }
    public string? clientSecret { get; set; }
}

[Authenticated(Roles = "Admin")]
public class OAuthApplicationController(OAuthStore store, ISessionContext session) : IService, IRequiresRequest
{
    public IRequest Request { get; set; } = null!;

    private void RequireAdministrator()
    {
        if (session.GetUser(Request)?.Policy.IsAdministrator != true) throw new UnauthorizedAccessException();
    }

    public object Get(GetOAuthApplication request)
    {
        RequireAdministrator();
        var app = store.Applications.Read();
        return new { clientId = app?.ClientId, callbackUrl = app?.CallbackUrl ?? OAuthApplication.CallbackFor(request.prefix) };
    }

    public void Post(UpdateOAuthApplication request)
    {
        RequireAdministrator();
        store.Applications.Update(request.action, request.clientId, request.clientSecret, request.prefix);
    }
}
