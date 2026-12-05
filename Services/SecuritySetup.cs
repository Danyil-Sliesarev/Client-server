using System.Globalization;
using System.Security.Claims;
using Booking.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace Booking.Services;

public static partial class SecuritySetup
{
    public static void AddBookingSecurity(this WebApplicationBuilder builder)
    {
        var settings = new TokenSettings(builder.Configuration["Auth:SigningKey"]);
        builder.Services.AddSingleton(settings);
        builder.Services.Configure<PasswordHasherOptions>(options => options.IterationCount = 220_000);
        builder.Services.AddScoped<IPasswordHasher<Account>, PasswordHasher<Account>>();
        builder.Services.AddScoped<AuthService>();
        var auth = builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.MapInboundClaims = false;
            options.IncludeErrorDetails = false;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true, ValidIssuer = TokenSettings.Issuer,
                ValidateAudience = true, ValidAudience = TokenSettings.Audience,
                ValidateLifetime = true, RequireExpirationTime = true,
                ValidateIssuerSigningKey = true, IssuerSigningKey = settings.Key,
                RoleClaimType = "role", NameClaimType = "sub",
                ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                ClockSkew = TimeSpan.FromSeconds(15)
            };
            options.Events = new JwtBearerEvents { OnTokenValidated = ValidateSession };
        });
        AddExternalAuth(builder, auth);
        builder.Services.AddAuthorization();
    }

    static partial void AddExternalAuth(WebApplicationBuilder builder, AuthenticationBuilder auth);

    private static async Task ValidateSession(TokenValidatedContext context)
    {
        var principal = context.Principal!;
        if (!int.TryParse(principal.FindFirstValue("sub"), NumberStyles.None, CultureInfo.InvariantCulture, out var userId)
            || !Guid.TryParse(principal.FindFirstValue("sid"), out var sessionId))
        {
            context.Fail("Invalid session.");
            return;
        }
        var services = context.HttpContext.RequestServices;
        var db = services.GetRequiredService<BookingDb>();
        var now = services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
        var role = principal.FindFirstValue("role");
        if (!await db.Sessions.AnyAsync(s => s.Id == sessionId && s.AccountId == userId &&
            s.ExpiresAt > now && s.RevokedAt == null && s.Account.Role == role, context.HttpContext.RequestAborted))
            context.Fail("Session expired or revoked.");
    }
}
