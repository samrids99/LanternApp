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
    // A placeholder until two OS releases have been compared (ADR 017).
    public const double MaxDriftFraction = 0.05;

    private static readonly RegionType[] Levels =
        [RegionType.Country, RegionType.Area, RegionType.Locality];

    public static async Task<WriteResult> WriteAsync(
        LanternDbContext db,
        IReadOnlyList<PlannedRegion> plan,
        bool commit,
        DateTimeOffset? now = null,
        bool acceptDrift = false,
        CancellationToken ct = default)
    {
        // Npgsql only accepts UTC for timestamp with time zone.
        var retiredAt = (now ?? DateTimeOffset.UtcNow).ToUniversalTime();

        // Disposing the transaction without committing rolls everything back,
        // which is how a rehearsal, a failure and a blocked drift all leave no trace.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var existing = await db.Regions.ToDictionaryAsync(region => region.SourceKey, ct);
        var activeBefore = existing.Values.Count(region => region.RetiredAt is null);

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

        var result = new WriteResult(added, updated, unchanged, retired, reactivated, parentChanges);

        // Checked before the commit, so a blocked run rolls back whatever was written
        // above. On the first run activeBefore is 0, and so are retired and parent
        // changes, so nothing is blocked.
        if (!acceptDrift)
        {
            var problems = DriftProblems(activeBefore, result);

            if (problems.Count > 0)
            {
                throw new DriftException(
                    result,
                    "The change is larger than expected:" + Environment.NewLine
                    + string.Join(Environment.NewLine, problems.Select(problem => "  " + problem)));
            }
        }

        if (commit)
        {
            await transaction.CommitAsync(ct);
        }

        return result;
    }

    private static List<string> DriftProblems(int activeBefore, WriteResult result)
    {
        var problems = new List<string>();
        var limit = activeBefore * MaxDriftFraction;

        if (result.Retired > limit)
        {
            problems.Add(
                $"{result.Retired:N0} of {activeBefore:N0} active regions would be retired "
                + $"({(double)result.Retired / activeBefore:P1}). The limit is {MaxDriftFraction:P0}.");
        }

        if (result.ParentChanges > limit)
        {
            problems.Add(
                $"{result.ParentChanges:N0} of {activeBefore:N0} active regions would change parent "
                + $"({(double)result.ParentChanges / activeBefore:P1}). The limit is {MaxDriftFraction:P0}.");
        }

        return problems;
    }
}
