using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.Json.Serialization;
using Booking.Data;
using Booking.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Booking.Api;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record Registration([Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(80, MinimumLength = 2)] string Name,
    [Required, StringLength(128, MinimumLength = 12)] string Password);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record Credentials([Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(128)] string Password);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RefreshRequest([Required, StringLength(43, MinimumLength = 43)] string RefreshToken);

[ApiController, Route("api/auth")]
public sealed partial class AuthController(AuthService auth) : ControllerBase
{
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("auth"), HttpPost("register")]
    public async Task<IActionResult> Register(Registration input, CancellationToken ct) =>
        StatusCode(201, await auth.RegisterAsync(input.Email, input.Name, input.Password, ct));

    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("auth"), HttpPost("login")]
    public Task<TokenPair> Login(Credentials input, CancellationToken ct) =>
        auth.LoginAsync(input.Email, input.Password, ct);

    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("auth"), HttpPost("refresh")]
    public Task<TokenPair> Refresh(RefreshRequest input, CancellationToken ct) =>
        auth.RefreshAsync(input.RefreshToken, ct);

    [Authorize, HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await auth.LogoutAsync(Guid.Parse(User.FindFirstValue("sid")!), Actor.From(User).Id, ct);
        return NoContent();
    }

    [Authorize, HttpGet("me")]
    public async Task<ActionResult<AccountView>> Me([FromServices] BookingDb db, CancellationToken ct)
    {
        var account = await db.Accounts.FindAsync([Actor.From(User).Id], ct);
        return account is null ? Unauthorized() : AccountView.From(account);
    }
}

