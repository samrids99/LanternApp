using Lantern.Domain.Regions;
using Lantern.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Lantern.Importer;

// Updated counts existing regions whose data changed. Reactivated counts regions that
// were retired and are back. A region can be in both. Unchanged is everything else
// that already existed and is still in the plan.
public sealed record WriteResult(
    int Added,
    int Updated,
    int Unchanged,
    int Retired,
    int Reactivated,
    int ParentChanges);

public static class RegionWriter
{
    private static readonly RegionType[] Levels =
        [RegionType.Country, RegionType.Area, RegionType.Locality];

    public static async Task<WriteResult> WriteAsync(
        LanternDbContext db,
        IReadOnlyList<PlannedRegion> plan,
        bool commit,
        DateTimeOffset? now = null,
        CancellationToken ct = default)
    {
        // Npgsql only accepts UTC for timestamp with time zone.
        var retiredAt = (now ?? DateTimeOffset.UtcNow).ToUniversalTime();

        // Disposing the transaction without committing rolls everything back,
        // which is how a rehearsal and a failure part-way both leave no trace.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var existing = await db.Regions.ToDictionaryAsync(region => region.SourceKey, ct);

        // Every region in the plan, whether it already existed or is new.
        var current = new Dictionary<string, Region>();

        int added = 0, updated = 0, unchanged = 0, reactivated = 0, parentChanges = 0;

        foreach (var level in Levels)
        {
            foreach (var planned in plan.Where(region => region.Type == level))
            {
                // The parent is one level up, so it was saved in the previous
                // pass and already has its generated id.
                int? parentId = planned.ParentKey is null
                    ? null
                    : current[planned.ParentKey].Id;

                if (existing.TryGetValue(planned.SourceKey, out var region))
                {
                    if (region.Type != planned.Type)
                    {
                        throw new InvalidDataException(
                            $"{planned.SourceKey} is a {region.Type} in the database but a "
                            + $"{planned.Type} in the plan. A region's level cannot change.");
                    }

                    var parentChanged = region.ParentRegionId != parentId;
                    var changed = parentChanged
                        || region.Name != planned.Name
                        || region.PostcodeDistrict != planned.PostcodeDistrict
                        || region.CentroidLat != planned.CentroidLat
                        || region.CentroidLng != planned.CentroidLng;
                    var wasRetired = region.RetiredAt is not null;

                    region.Name = planned.Name;
                    region.ParentRegionId = parentId;
                    region.PostcodeDistrict = planned.PostcodeDistrict;
                    region.CentroidLat = planned.CentroidLat;
                    region.CentroidLng = planned.CentroidLng;
                    region.RetiredAt = null;

                    if (parentChanged) parentChanges++;
                    if (changed) updated++;
                    if (wasRetired) reactivated++;
                    if (!changed && !wasRetired) unchanged++;
                }
                else
                {
                    region = new Region
                    {
                        SourceKey = planned.SourceKey,
                        Name = planned.Name,
                        Type = planned.Type,
                        ParentRegionId = parentId,
                        PostcodeDistrict = planned.PostcodeDistrict,
                        CentroidLat = planned.CentroidLat,
                        CentroidLng = planned.CentroidLng,
                    };

                    db.Regions.Add(region);
                    added++;
                }

                current[planned.SourceKey] = region;
            }

            await db.SaveChangesAsync(ct);
        }

        // Anything that was in the database but is no longer in the plan is retired,
        // never deleted. One that was already retired keeps its original date.
        var retired = 0;

        foreach (var region in existing.Values)
        {
            if (current.ContainsKey(region.SourceKey) || region.RetiredAt is not null)
            {
                continue;
            }

            region.RetiredAt = retiredAt;
            retired++;
        }

        await db.SaveChangesAsync(ct);

        if (commit)
        {
            await transaction.CommitAsync(ct);
        }

        return new WriteResult(added, updated, unchanged, retired, reactivated, parentChanges);
    }
}
