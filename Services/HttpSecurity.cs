using System.Threading.RateLimiting;

namespace Booking.Services;

public static class HttpSecurity
{
    public static void AddHttpSecurity(this WebApplicationBuilder builder)
    {
        var origins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [];
        builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
        {
            if (origins.Length > 0) policy.WithOrigins(origins);
            policy.WithMethods("GET", "POST", "PUT", "DELETE")
                .WithHeaders("Authorization", "Content-Type");
        }));
        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 25, Window = TimeSpan.FromMinutes(1), QueueLimit = 0
                }));
            options.AddPolicy("events", _ => RateLimitPartition.GetConcurrencyLimiter("events",
                _ => new ConcurrencyLimiterOptions { PermitLimit = 40, QueueLimit = 0 }));
        });
        builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = PhotoStorage.Limit + 8192);
    }

    public static void UseHttpSecurity(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment())
        {
            app.UseHsts();
            app.UseHttpsRedirection();
        }

        app.Use(async (context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                var response = context.Response;
                response.Headers["X-Content-Type-Options"] = "nosniff";
                response.Headers["X-Frame-Options"] = "DENY";
                response.Headers["Referrer-Policy"] = "no-referrer";
                response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
                if (context.Request.Path.StartsWithSegments("/api/auth"))
                    response.Headers.CacheControl = "no-store";
                var swagger = context.Request.Path.StartsWithSegments("/swagger");
                response.Headers["Content-Security-Policy"] =
                    "default-src 'self'; base-uri 'none'; frame-ancestors 'none'; object-src 'none'; img-src 'self' data:; " +
                    (swagger ? "script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline';"
                        : "script-src 'self'; style-src 'self'; form-action 'self';");
                return Task.CompletedTask;
            });
            await next();
        });
        app.UseCors();
        app.UseRateLimiter();
    }
}
