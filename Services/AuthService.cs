using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Booking.Api;
using Booking.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace Booking.Services;

public sealed class TokenSettings
{
    public const string Issuer = "booking-monolith";
    public const string Audience = "booking-api";
    public SymmetricSecurityKey Key { get; }

    public TokenSettings(string? encodedKey)
    {
        byte[] key;
        try { key = Convert.FromBase64String(encodedKey ?? ""); }
        catch (FormatException) { throw new InvalidOperationException("Auth:SigningKey must be Base64."); }
        if (key.Length < 32) throw new InvalidOperationException("Set Auth__SigningKey to at least 32 random bytes in Base64.");
        Key = new SymmetricSecurityKey(key);
    }
}

public sealed record AccountView(int Id, string Email, string Name, string Role)
{
    public static AccountView From(Account account) => new(account.Id, account.Email, account.DisplayName, account.Role);
}

public sealed record TokenPair(string AccessToken, string RefreshToken, DateTimeOffset ExpiresAt, AccountView User);

public sealed partial class AuthService(BookingDb db, TokenSettings settings, IPasswordHasher<Account> hasher, TimeProvider time)
{
    private static readonly string DummyHash = new PasswordHasher<Account>().HashPassword(new Account(), NewSecret());

    public async Task<AccountView> RegisterAsync(string email, string name, string password, CancellationToken ct)
    {
        var normalized = Normalize(email);
        if (normalized.EndsWith("@oauth.invalid", StringComparison.Ordinal) || name.Trim().Length < 2)
            throw DomainError.Invalid("Некоректна адреса або ім’я.");
        var account = new Account { Email = normalized, DisplayName = name.Trim(), Role = "client" };
        account.PasswordHash = hasher.HashPassword(account, password);
        db.Accounts.Add(account);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException e) when (e.InnerException is SqliteException { SqliteExtendedErrorCode: 2067 })
        {
            throw DomainError.Conflict("Обліковий запис із цією адресою вже існує.");
        }
        return AccountView.From(account);
    }

    public async Task<TokenPair> LoginAsync(string email, string password, CancellationToken ct)
    {
        var account = await db.Accounts.SingleOrDefaultAsync(a => a.Email == Normalize(email), ct);
        var result = hasher.VerifyHashedPassword(account ?? new Account(), account?.PasswordHash ?? DummyHash, password);
        if (account?.PasswordHash is null || result == PasswordVerificationResult.Failed)
            throw new DomainError(401, "Невірна адреса або пароль.");
        if (result == PasswordVerificationResult.SuccessRehashNeeded)
            account.PasswordHash = hasher.HashPassword(account, password);
        return await IssueAsync(account, ct);
    }

    public async Task<TokenPair> IssueAsync(Account account, CancellationToken ct)
    {
        var refresh = NewSecret();
        var session = new LoginSession
        {
            Id = Guid.NewGuid(), Account = account, RefreshHash = Hash(refresh),
            ExpiresAt = time.GetUtcNow().UtcDateTime.AddDays(7)
        };
        db.Sessions.Add(session);
        await db.SaveChangesAsync(ct);
        return Mint(account, session.Id, refresh);
    }

    public async Task<TokenPair> RefreshAsync(string presented, CancellationToken ct)
    {
        var previousHash = Hash(presented);
        var now = time.GetUtcNow().UtcDateTime;
        var active = db.Sessions.Where(s => s.RefreshHash == previousHash && s.RevokedAt == null && s.ExpiresAt > now);
        var session = await active.AsNoTracking().Include(s => s.Account).SingleOrDefaultAsync(ct);
        if (session is null) throw new DomainError(401, "Сеанс завершено.");
        var refresh = NewSecret();
        var newHash = Hash(refresh);
        if (await active.ExecuteUpdateAsync(s => s.SetProperty(x => x.RefreshHash, newHash), ct) != 1)
            throw new DomainError(401, "Сеанс завершено.");
        return Mint(session.Account, session.Id, refresh);
    }

    public async Task LogoutAsync(Guid sessionId, int accountId, CancellationToken ct)
    {
        var now = time.GetUtcNow().UtcDateTime;
        await db.Sessions.Where(s => s.Id == sessionId && s.AccountId == accountId && s.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now), ct);
    }

    private TokenPair Mint(Account account, Guid session, string refresh)
    {
        var now = time.GetUtcNow();
        var expires = now.AddMinutes(10);
        var claims = new[]
        {
            new Claim("sub", account.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new Claim("role", account.Role),
            new Claim("sid", session.ToString()),
            new Claim("jti", Guid.NewGuid().ToString("N")),
            new Claim("iat", now.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture), ClaimValueTypes.Integer64)
        };
        var jwt = new JwtSecurityToken(TokenSettings.Issuer, TokenSettings.Audience, claims,
            now.UtcDateTime, expires.UtcDateTime, new SigningCredentials(settings.Key, SecurityAlgorithms.HmacSha256));
        return new(new JwtSecurityTokenHandler().WriteToken(jwt), refresh, expires, AccountView.From(account));
    }

    public static string Normalize(string email) => email.Trim().ToLowerInvariant();
    private static string NewSecret() => Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
