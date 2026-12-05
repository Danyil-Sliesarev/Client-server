using Booking.Data;
using Booking.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var database = builder.Configuration.GetConnectionString("Booking") ?? "Data Source=data/booking.db";
Directory.CreateDirectory("data");
builder.Services.AddDbContext<BookingDb>(options => options.UseSqlite(database));
builder.Services.AddScoped<CatalogRepository>();
builder.Services.AddScoped<CatalogService>();
builder.Services.AddHealthChecks();
var app = builder.Build();
using (var scope = app.Services.CreateScope())
    await scope.ServiceProvider.GetRequiredService<BookingDb>().Database.MigrateAsync();
app.MapHealthChecks("/health");
await app.RunAsync();
