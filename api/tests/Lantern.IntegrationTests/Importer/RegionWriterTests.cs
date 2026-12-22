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
        await using (var db = _fixture.CreateContext())
        {
            var result = await RegionWriter.WriteAsync(db, TinyPlan(), commit: true);
            Assert.Equal(3, result.Added);
        }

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
    public async Task A_table_that_already_has_regions_is_refused()
    {
        await using (var db = _fixture.CreateContext())
        {
            await RegionWriter.WriteAsync(db, TinyPlan(), commit: true);
        }

        await using var second = _fixture.CreateContext();

        await Assert.ThrowsAsync<NotSupportedException>(
            () => RegionWriter.WriteAsync(second, TinyPlan(), commit: true));
    }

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
