using System.Security.Claims;
using Booking.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Booking.Api;

public sealed partial class AuthController
{
    [HttpGet("methods")]
    public IActionResult Methods([FromServices] IConfiguration config) =>
        Ok(new { github = Request.IsHttps && SecuritySetup.GitHubEnabled(config) });

    [HttpGet("github"), EnableRateLimiting("auth")]
    public IActionResult GitHubStart([FromServices] IConfiguration config)
    {
        if (!SecuritySetup.GitHubEnabled(config)) return NotFound();
        if (!Request.IsHttps) throw DomainError.Invalid("Для входу через GitHub потрібен HTTPS.");
        return Challenge(new AuthenticationProperties { RedirectUri = "/?oauth=complete" }, SecuritySetup.GitHub);
    }

    [HttpGet("github/csrf"), EnableRateLimiting("auth")]
    public async Task<IActionResult> GitHubCsrf([FromServices] IConfiguration config, [FromServices] IAntiforgery csrf)
    {
        if (!SecuritySetup.GitHubEnabled(config)) return NotFound();
        if (!Request.IsHttps) throw DomainError.Invalid("Для входу через GitHub потрібен HTTPS.");
        var ticket = await HttpContext.AuthenticateAsync(SecuritySetup.ExternalCookie);
        if (!ticket.Succeeded) return Unauthorized();
        return Ok(new { token = csrf.GetAndStoreTokens(HttpContext).RequestToken });
    }

    [HttpPost("github/complete"), EnableRateLimiting("auth")]
    public async Task<IActionResult> GitHubComplete([FromServices] IConfiguration config,
        [FromServices] IAntiforgery csrf, CancellationToken ct)
    {
        if (!SecuritySetup.GitHubEnabled(config)) return NotFound();
        if (!Request.IsHttps) throw DomainError.Invalid("Для входу через GitHub потрібен HTTPS.");
        var ticket = await HttpContext.AuthenticateAsync(SecuritySetup.ExternalCookie);
        if (!ticket.Succeeded) return Unauthorized();
        try { await csrf.ValidateRequestAsync(HttpContext); }
        catch (AntiforgeryValidationException) { throw DomainError.Invalid("Некоректний CSRF-токен."); }
        var id = ticket.Principal!.FindFirstValue("github_id");
        if (id is null) return Unauthorized();
        var session = await auth.GitHubLoginAsync(id, ticket.Principal.FindFirstValue("github_name") ?? "GitHub", ct);
        await HttpContext.SignOutAsync(SecuritySetup.ExternalCookie);
        return Ok(session);
    }
}
