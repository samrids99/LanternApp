using Lantern.Domain.Regions;
using Lantern.Importer;
using Lantern.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;

namespace Lantern.IntegrationTests.Importer;

[Collection(PostgresCollection.Name)]
public class RegionWriterDriftTests : IAsyncLifetime
{
    private readonly PostgresFixture _fixture;

    public RegionWriterDriftTests(PostgresFixture fixture) => _fixture = fixture;

    public async Task InitializeAsync() => await _fixture.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task The_first_write_into_an_empty_table_is_never_blocked()
    {
        var result = await WriteAsync(BigPlan(20));

        Assert.Equal(22, result.Added);
        Assert.Equal(22, await ActiveCountAsync());
    }

    [Fact]
    public async Task A_small_change_is_allowed()
    {
        await WriteAsync(BigPlan(40));

        // One of 42 active regions is about 2.4%, under the 5% limit.
        var result = await WriteAsync(BigPlan(39));

        Assert.Equal(1, result.Retired);
    }

    [Fact]
    public async Task Retiring_too_many_is_blocked_and_nothing_changes()
    {
        await WriteAsync(BigPlan(20));

        // Three of 22 active regions is about 13.6%.
        var exception = await Assert.ThrowsAsync<DriftException>(() => WriteAsync(BigPlan(17)));

        Assert.Equal(3, exception.Result.Retired);
        Assert.Equal(22, await ActiveCountAsync());
    }

    [Fact]
    public async Task Moving_too_many_to_a_new_parent_is_blocked_and_nothing_changes()
    {
        await WriteAsync(BigPlan(20));

        var moved = BigPlan(20, "administrative:uri:copeland");
        moved.Add(new PlannedRegion(
            "administrative:uri:cumberland", "Cumberland", RegionType.Area, "country:england",
            "England", null, 54.7, -3.0));

        var exception = await Assert.ThrowsAsync<DriftException>(() => WriteAsync(moved));

        Assert.Equal(20, exception.Result.ParentChanges);

        await using var read = _fixture.CreateContext();
        Assert.Equal(22, await read.Regions.CountAsync());
    }

    [Fact]
    public async Task Accepting_drift_lets_a_large_change_through()
    {
        await WriteAsync(BigPlan(20));

        var result = await WriteAsync(BigPlan(17), acceptDrift: true);

        Assert.Equal(3, result.Retired);
        Assert.Equal(19, await ActiveCountAsync());
    }

    private async Task<WriteResult> WriteAsync(List<PlannedRegion> plan, bool acceptDrift = false)
    {
        await using var db = _fixture.CreateContext();
        return await RegionWriter.WriteAsync(db, plan, commit: true, acceptDrift: acceptDrift);
    }

    private async Task<int> ActiveCountAsync()
    {
        await using var db = _fixture.CreateContext();
        return await db.Regions.CountAsync(region => region.RetiredAt == null);
    }

    // One Country, one Area and the given number of Localities in it.
    private static List<PlannedRegion> BigPlan(
        int localities, string areaKey = "administrative:uri:cumberland")
    {
        var plan = new List<PlannedRegion>
        {
            new("country:england", "England", RegionType.Country, null,
                "England", null, 52.4, -1.4),
            new(areaKey, "Cumberland", RegionType.Area, "country:england",
                "England", null, 54.7, -3.0),
        };

        for (var i = 0; i < localities; i++)
        {
            plan.Add(new($"osgb:{i}", $"Place {i}", RegionType.Locality, areaKey,
                "England", "CA12", 54.6, -3.0));
        }

        return plan;
    }
}
