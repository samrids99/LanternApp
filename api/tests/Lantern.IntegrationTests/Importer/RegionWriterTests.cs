using Lantern.Domain.Regions;
using Lantern.Importer;
using Lantern.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;

namespace Lantern.IntegrationTests.Importer;

[Collection(PostgresCollection.Name)]
public class RegionWriterTests : IAsyncLifetime
{
    private readonly PostgresFixture _fixture;

    public RegionWriterTests(PostgresFixture fixture) => _fixture = fixture;

    public async Task InitializeAsync() => await _fixture.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task A_plan_is_written_with_generated_ids_and_linked_parents()
    {
        var result = await WriteAsync(TinyPlan());

        Assert.Equal(new WriteResult(3, 0, 0, 0, 0, 0), result);

        await using var read = _fixture.CreateContext();
        var regions = await read.Regions.ToListAsync();

        var england = regions.Single(r => r.SourceKey == "country:england");
        var area = regions.Single(r => r.SourceKey == "administrative:uri:cumberland");
        var locality = regions.Single(r => r.SourceKey == "osgb:1");

        Assert.Null(england.ParentRegionId);
        Assert.Equal(england.Id, area.ParentRegionId);
        Assert.Equal(area.Id, locality.ParentRegionId);
        Assert.Equal("CA12", locality.PostcodeDistrict);
        Assert.Null(locality.RetiredAt);
    }

    [Fact]
    public async Task A_rehearsal_writes_nothing()
    {
        await using (var db = _fixture.CreateContext())
        {
            var result = await RegionWriter.WriteAsync(db, TinyPlan(), commit: false);
            Assert.Equal(3, result.Added);
        }

        await using var read = _fixture.CreateContext();
        Assert.Empty(await read.Regions.ToListAsync());
    }

    [Fact]
    public async Task A_failure_part_way_through_writes_nothing()
    {
        // The two Localities share a key, so the third pass fails after the
        // Countries and Areas have already been saved.
        var plan = TinyPlan()
            .Append(new PlannedRegion(
                "osgb:1", "Keswick again", RegionType.Locality,
                "administrative:uri:cumberland", "England", "CA12", 54.6, -3.13))
            .ToList();

        await using (var db = _fixture.CreateContext())
        {
            await Assert.ThrowsAsync<DbUpdateException>(
                () => RegionWriter.WriteAsync(db, plan, commit: true));
        }

        await using var read = _fixture.CreateContext();
        Assert.Empty(await read.Regions.ToListAsync());
    }

    [Fact]
    public async Task Writing_the_same_plan_twice_changes_nothing()
    {
        await WriteAsync(TinyPlan());

        var second = await WriteAsync(TinyPlan());

        Assert.Equal(new WriteResult(0, 0, 3, 0, 0, 0), second);
    }

    [Fact]
    public async Task A_changed_region_is_updated_and_keeps_its_id()
    {
        await WriteAsync(TinyPlan());
        var idBefore = await IdOfAsync("osgb:1");

        var plan = TinyPlan();
        plan[2] = plan[2] with { Name = "Keswick Renamed", PostcodeDistrict = "CA13", CentroidLat = 54.7 };

        var result = await WriteAsync(plan);

        Assert.Equal(new WriteResult(0, 1, 2, 0, 0, 0), result);

        await using var read = _fixture.CreateContext();
        var saved = await read.Regions.SingleAsync(r => r.SourceKey == "osgb:1");
        Assert.Equal(idBefore, saved.Id);
        Assert.Equal("Keswick Renamed", saved.Name);
        Assert.Equal("CA13", saved.PostcodeDistrict);
        Assert.Equal(54.7, saved.CentroidLat);
    }

    [Fact]
    public async Task A_region_that_moves_to_a_new_parent_is_updated()
    {
        await WriteAsync(TinyPlan());

        var plan = TinyPlan();
        plan.Insert(2, new PlannedRegion(
            "administrative:uri:copeland", "Copeland", RegionType.Area, "country:england",
            "England", null, 54.4, -3.4));
        plan[3] = plan[3] with { ParentKey = "administrative:uri:copeland" };

        var result = await WriteAsync(plan);

        Assert.Equal(1, result.Added);
        Assert.Equal(1, result.ParentChanges);

        await using var read = _fixture.CreateContext();
        var copeland = await read.Regions.SingleAsync(r => r.SourceKey == "administrative:uri:copeland");
        var locality = await read.Regions.SingleAsync(r => r.SourceKey == "osgb:1");
        Assert.Equal(copeland.Id, locality.ParentRegionId);
    }

    [Fact]
    public async Task A_region_missing_from_the_plan_is_retired_not_deleted()
    {
        await WriteAsync(TinyPlan());
        var retiredAt = new DateTimeOffset(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

        var result = await WriteAsync(WithoutLocality(), retiredAt);

        Assert.Equal(1, result.Retired);

        await using var read = _fixture.CreateContext();
        Assert.Equal(3, await read.Regions.CountAsync());
        var locality = await read.Regions.SingleAsync(r => r.SourceKey == "osgb:1");
        Assert.Equal(retiredAt, locality.RetiredAt);
    }

    [Fact]
    public async Task A_region_that_is_already_retired_keeps_its_original_date()
    {
        await WriteAsync(TinyPlan());
        var first = new DateTimeOffset(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);
        var later = new DateTimeOffset(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);
        await WriteAsync(WithoutLocality(), first);

        var result = await WriteAsync(WithoutLocality(), later);

        Assert.Equal(0, result.Retired);

        await using var read = _fixture.CreateContext();
        var locality = await read.Regions.SingleAsync(r => r.SourceKey == "osgb:1");
        Assert.Equal(first, locality.RetiredAt);
    }

    [Fact]
    public async Task A_retired_region_that_returns_is_reactivated_with_the_same_id()
    {
        await WriteAsync(TinyPlan());
        var idBefore = await IdOfAsync("osgb:1");
        await WriteAsync(WithoutLocality());

        var result = await WriteAsync(TinyPlan());

        Assert.Equal(1, result.Reactivated);

        await using var read = _fixture.CreateContext();
        var locality = await read.Regions.SingleAsync(r => r.SourceKey == "osgb:1");
        Assert.Equal(idBefore, locality.Id);
        Assert.Null(locality.RetiredAt);
    }

    [Fact]
    public async Task A_region_whose_level_changes_fails()
    {
        await WriteAsync(TinyPlan());

        var plan = TinyPlan();
        plan[2] = plan[2] with { Type = RegionType.Area, ParentKey = "country:england" };

        await Assert.ThrowsAsync<InvalidDataException>(() => WriteAsync(plan));
    }

    // These tests are about how rows are updated and retired, on tiny plans where any change
    // is far over the drift limit. The limits themselves are tested in RegionWriterDriftTests.
    private async Task<WriteResult> WriteAsync(List<PlannedRegion> plan, DateTimeOffset? now = null)
    {
        await using var db = _fixture.CreateContext();
        return await RegionWriter.WriteAsync(db, plan, commit: true, now, acceptDrift: true);
    }

    private async Task<int> IdOfAsync(string sourceKey)
    {
        await using var db = _fixture.CreateContext();
        return (await db.Regions.SingleAsync(r => r.SourceKey == sourceKey)).Id;
    }

    private static List<PlannedRegion> WithoutLocality() =>
        TinyPlan().Where(region => region.SourceKey != "osgb:1").ToList();

    private static List<PlannedRegion> TinyPlan() =>
    [
        new("country:england", "England", RegionType.Country, null,
            "England", null, 52.4, -1.4),
        new("administrative:uri:cumberland", "Cumberland", RegionType.Area, "country:england",
            "England", null, 54.7, -3.0),
        new("osgb:1", "Keswick", RegionType.Locality, "administrative:uri:cumberland",
            "England", "CA12", 54.6, -3.13),
    ];
}
