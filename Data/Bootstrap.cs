using Booking.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Booking.Data;

public static class Bootstrap
{
    public static async Task InitializeAsync(WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BookingDb>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<Account>>();
        await db.Database.MigrateAsync();
        await EnsureAsync("Admin", "admin", "Адміністратор");
        var manager = await EnsureAsync("Manager", "manager", "Команда простору");
        if (app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("Demo:Enabled") && manager is not null
            && !await db.Resources.AnyAsync())
        {
            db.Resources.AddRange(
                new Resource { Owner = manager, Name = "Переговорна «Обрій»", Type = "room", HourlyPriceCents = 1800,
                    Description = "Кімната для шести людей з великим столом і екраном для презентацій." },
                new Resource { Owner = manager, Name = "Робоче місце біля вікна", Type = "desk", HourlyPriceCents = 800,
                    Description = "Тихе місце з монітором і природним світлом для зосередженої роботи." },
                new Resource { Owner = manager, Name = "Комплект для запису", Type = "equipment", HourlyPriceCents = 1200,
                    Description = "Мікрофон, навушники та стійка для запису голосу й онлайн-подій." });
            await db.SaveChangesAsync();
        }

        async Task<Account?> EnsureAsync(string prefix, string role, string name)
        {
            var email = app.Configuration[$"Bootstrap:{prefix}Email"];
            var password = app.Configuration[$"Bootstrap:{prefix}Password"];
            if (string.IsNullOrWhiteSpace(email) && string.IsNullOrEmpty(password)) return null;
            if (string.IsNullOrWhiteSpace(email) || password is null || password.Length is < 12 or > 128
                || !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(email))
                throw new InvalidOperationException($"Set valid bootstrap credentials for {prefix}.");
            var normalized = AuthService.Normalize(email);
            var account = await db.Accounts.SingleOrDefaultAsync(a => a.Email == normalized);
            if (account is not null)
            {
                if (account.Role == role) return account;
                app.Logger.LogWarning("Bootstrap for {Role} skipped because the account already has another role.", role);
                return null;
            }
            account = new Account { Email = normalized, DisplayName = name, Role = role };
            account.PasswordHash = hasher.HashPassword(account, password);
            db.Accounts.Add(account);
            await db.SaveChangesAsync();
            return account;
        }
    }
}
