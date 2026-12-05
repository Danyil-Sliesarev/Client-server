using Booking.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Booking.Services;

public sealed partial class AuthService
{
    public async Task<TokenPair> GitHubLoginAsync(string id, string name, CancellationToken ct)
    {
        var subject = $"github:{id}";
        var account = await db.Accounts.SingleOrDefaultAsync(a => a.ExternalSubject == subject, ct);
        if (account is not null) return await IssueAsync(account, ct);
        account = new Account
        {
            ExternalSubject = subject, Email = $"github+{id}@oauth.invalid", DisplayName = name, Role = "client"
        };
        try { return await IssueAsync(account, ct); }
        catch (DbUpdateException e) when (e.InnerException is SqliteException { SqliteExtendedErrorCode: 2067 })
        {
            db.ChangeTracker.Clear();
            account = await db.Accounts.SingleAsync(a => a.ExternalSubject == subject, ct);
            return await IssueAsync(account, ct);
        }
    }
}
