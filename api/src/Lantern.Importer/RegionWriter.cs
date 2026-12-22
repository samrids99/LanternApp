using Lantern.Domain.Regions;
using Lantern.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Lantern.Importer;

public sealed record WriteResult(int Added);

public static class RegionWriter
{
    private static readonly RegionType[] Levels =
        [RegionType.Country, RegionType.Area, RegionType.Locality];

    public static async Task<WriteResult> WriteAsync(
        LanternDbContext db,
        IReadOnlyList<PlannedRegion> plan,
        bool commit,
        CancellationToken ct = default)
    {
        // Disposing the transaction without committing rolls everything back,
        // which is how a rehearsal and a failure part-way both leave no trace.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        if (await db.Regions.AnyAsync(ct))
        {
            throw new NotSupportedException(
                "The writer can only fill an empty table so far. Updating and retiring come next.");
        }

        var written = new Dictionary<string, Region>();

        foreach (var level in Levels)
        {
            foreach (var planned in plan.Where(region => region.Type == level))
            {
                var region = new Region
                {
                    SourceKey = planned.SourceKey,
                    Name = planned.Name,
                    Type = planned.Type,
                    // The parent is one level up, so it was saved in the previous
                    // pass and already has its generated id.
                    ParentRegionId = planned.ParentKey is null
                        ? null
                        : written[planned.ParentKey].Id,
                    PostcodeDistrict = planned.PostcodeDistrict,
                    CentroidLat = planned.CentroidLat,
                    CentroidLng = planned.CentroidLng,
                };

                db.Regions.Add(region);
                written[planned.SourceKey] = region;
            }

            await db.SaveChangesAsync(ct);
        }

        if (commit)
        {
            await transaction.CommitAsync(ct);
        }

        return new WriteResult(written.Count);
    }
}
