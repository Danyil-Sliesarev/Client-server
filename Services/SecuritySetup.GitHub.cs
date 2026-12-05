using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OAuth;

namespace Booking.Services;

public static partial class SecuritySetup
{
    internal const string ExternalCookie = "ExternalTicket";
    internal const string GitHub = "GitHub";

    public static bool GitHubEnabled(IConfiguration config) =>
        !string.IsNullOrWhiteSpace(config["GitHub:ClientId"]) &&
        !string.IsNullOrWhiteSpace(config["GitHub:ClientSecret"]);

    static partial void AddExternalAuth(WebApplicationBuilder builder, AuthenticationBuilder auth)
    {
        builder.Services.AddAntiforgery(options =>
        {
            options.HeaderName = "X-CSRF-Token";
            options.Cookie.Name = "__Host-BookingCsrf";
            options.Cookie.Path = "/";
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Strict;
        });
        if (!GitHubEnabled(builder.Configuration)) return;

        auth.AddCookie(ExternalCookie, options =>
        {
            options.Cookie.Name = "__Host-BookingExternal";
            options.Cookie.Path = "/";
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.ExpireTimeSpan = TimeSpan.FromMinutes(3);
            options.SlidingExpiration = false;
        });
        auth.AddOAuth(GitHub, options =>
        {
            options.ClientId = builder.Configuration["GitHub:ClientId"]!;
            options.ClientSecret = builder.Configuration["GitHub:ClientSecret"]!;
            options.SignInScheme = ExternalCookie;
            options.CallbackPath = "/signin-github";
            options.AuthorizationEndpoint = "https://github.com/login/oauth/authorize";
            options.TokenEndpoint = "https://github.com/login/oauth/access_token";
            options.UserInformationEndpoint = "https://api.github.com/user";
            options.UsePkce = true;
            options.SaveTokens = false;
            options.BackchannelTimeout = TimeSpan.FromSeconds(8);
            options.Scope.Add("read:user");
            if (builder.Environment.IsDevelopment() && builder.Configuration["GitHub:DevelopmentBaseUrl"] is { Length: > 0 } test)
            {
                if (!Uri.TryCreate(test, UriKind.Absolute, out var address) || !address.IsLoopback
                    || address.Scheme is not ("http" or "https") || address.Query.Length != 0)
                    throw new InvalidOperationException("GitHub:DevelopmentBaseUrl must be a loopback URL.");
                var root = address.AbsoluteUri.TrimEnd('/');
                options.AuthorizationEndpoint = root + "/authorize";
                options.TokenEndpoint = root + "/token";
                options.UserInformationEndpoint = root + "/user";
            }
            options.Events.OnCreatingTicket = LoadGitHubProfile;
            options.Events.OnRemoteFailure = context =>
            {
                context.HandleResponse();
                context.Response.Redirect("/?oauth=error");
                return Task.CompletedTask;
            };
        });
    }

    private static async Task LoadGitHubProfile(OAuthCreatingTicketContext context)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, context.Options.UserInformationEndpoint);
        request.Headers.UserAgent.ParseAdd("BookingCourseProject/1.0");
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", context.AccessToken);
        using var response = await context.Backchannel.SendAsync(request, context.HttpContext.RequestAborted);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(context.HttpContext.RequestAborted);
        using var payload = await JsonDocument.ParseAsync(stream, cancellationToken: context.HttpContext.RequestAborted);
        var profile = payload.RootElement;
        if (!profile.TryGetProperty("id", out var id) || !id.TryGetInt64(out var number) || number <= 0)
            throw new InvalidOperationException("GitHub profile has no valid identifier.");
        var name = profile.TryGetProperty("login", out var login) ? login.GetString() : null;
        context.Identity!.AddClaim(new Claim("github_id", number.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        context.Identity.AddClaim(new Claim("github_name", string.IsNullOrWhiteSpace(name) ? "GitHub" : name[..Math.Min(name.Length, 80)]));
    }
}
