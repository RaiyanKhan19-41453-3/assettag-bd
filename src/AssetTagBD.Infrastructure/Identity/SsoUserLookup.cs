using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Domain.Entities;
using AssetTagBD.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AssetTagBD.Infrastructure.Identity;

/// <summary>
/// Looks up a user by its linked external identity. The callback runs before a
/// tenant claim exists, so the tenant query filter must be bypassed here; the
/// provider/subject pair is the authority, never the asserted email address.
/// </summary>
public sealed class SsoUserLookup : ISsoUserLookup
{
    private readonly AppDbContext _db;

    public SsoUserLookup(AppDbContext db)
    {
        _db = db;
    }

    public Task<User?> FindByProviderSubjectAsync(
        string provider,
        string subject,
        CancellationToken cancellationToken = default) =>
        _db.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                user => user.SsoProvider == provider && user.SsoSubject == subject,
                cancellationToken);
}
