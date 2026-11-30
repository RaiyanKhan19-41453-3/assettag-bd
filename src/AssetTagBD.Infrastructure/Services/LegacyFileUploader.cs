using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AssetTagBD.Infrastructure.Services;

/// <summary>One-time upgrade path: any attachments still stored as bytea are
/// uploaded to MinIO and the inline bytes cleared. Idempotent by ObjectKey.</summary>
public static class LegacyFileUploader
{
    public static async Task MigrateAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var storage = scope.ServiceProvider.GetRequiredService<IObjectStorage>();

        var pending = await db.AssetFiles.IgnoreQueryFilters()
            .Where(x => x.Content != null && x.ObjectKey.StartsWith("legacy/"))
            .ToListAsync();
        if (pending.Count == 0) return;

        await storage.EnsureBucketAsync();
        foreach (var file in pending)
        {
            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            file.ObjectKey = $"tenants/{file.TenantId}/assets/{file.AssetId}/{file.Id:N}{extension}";
            await using var stream = new MemoryStream(file.Content!);
            await storage.PutAsync(file.ObjectKey, stream, file.ContentType);
            file.Content = null;
        }
        await db.SaveChangesAsync();
    }
}
