using Booking.Api;
using Booking.Data;
using Booking.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var database = builder.Configuration.GetConnectionString("Booking") ?? "Data Source=runtime/booking.db";
Directory.CreateDirectory("runtime");
builder.Services.AddDbContext<BookingDb>(options => options.UseSqlite(database));
builder.Services.AddScoped<CatalogRepository>();
builder.Services.AddScoped<CatalogService>();
builder.Services.AddScoped<ReservationRepository>();
builder.Services.AddScoped<ReservationService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddControllers();
builder.Services.AddSwaggerGen(options => options.OperationFilter<SwaggerDescriptions>());
builder.Services.AddHttpClient("blob", client => client.Timeout = TimeSpan.FromSeconds(8))
    .RemoveAllLoggers();
builder.Services.AddScoped<PhotoStorage>();
builder.Services.AddMemoryCache();
builder.Services.AddScoped<CurrencyService>();
builder.Services.AddHttpClient("currency", client =>
{
    client.BaseAddress = new Uri(builder.Configuration["Currency:BaseUrl"]!);
    client.Timeout = TimeSpan.FromSeconds(4);
});
builder.Services.AddHostedService<NotificationWorker>();
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();
var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.Use(async (context, next) =>
{
    try { await next(); }
    catch (DomainError error) when (!context.Response.HasStarted)
    {
        await Results.Problem(statusCode: error.Status, detail: error.Message).ExecuteAsync(context);
    }
});
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<BookingDb>();
    await db.Database.MigrateAsync();
    if (!await db.Accounts.AnyAsync())
    {
        db.Accounts.Add(new Account { Email = "demo@localhost.test", DisplayName = "Демонстрація", Role = "admin" });
        await db.SaveChangesAsync();
    }
}
app.UseSwagger();
app.UseSwaggerUI();
app.MapHealthChecks("/health");
app.MapControllers();
await app.RunAsync();


