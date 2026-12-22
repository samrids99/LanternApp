using Lantern.Domain.Regions;
using Lantern.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;

namespace Lantern.IntegrationTests.Persistence;

[Collection(PostgresCollection.Name)]
public class RegionPersistenceTests : IAsyncLifetime
{
    private readonly PostgresFixture _fixture;

    public RegionPersistenceTests(PostgresFixture fixture) => _fixture = fixture;

    public async Task InitializeAsync() => await _fixture.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task The_database_generates_ids()
    {
        await using var db = _fixture.CreateContext();
        var england = NewRegion("country:england", "England");
        var wales = NewRegion("country:wales", "Wales");

        db.Regions.AddRange(england, wales);
        await db.SaveChangesAsync();

        Assert.True(england.Id > 0);
        Assert.True(wales.Id > 0);
        Assert.NotEqual(england.Id, wales.Id);
    }

    [Fact]
    public async Task A_source_key_cannot_be_used_twice()
    {
        await using var db = _fixture.CreateContext();

        db.Regions.AddRange(
            NewRegion("country:england", "England"),
            NewRegion("country:england", "Also England"));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task The_postcode_district_and_retired_date_round_trip()
    {
        var retiredAt = new DateTimeOffset(2026, 12, 1, 9, 30, 0, TimeSpan.Zero);

        await using (var db = _fixture.CreateContext())
        {
            db.Regions.Add(new Region
            {
                SourceKey = "osgb:1",
                Name = "Keswick",
                Type = RegionType.Locality,
                PostcodeDistrict = "CA12",
                CentroidLat = 54.6,
                CentroidLng = -3.13,
                RetiredAt = retiredAt,
            });
            await db.SaveChangesAsync();
        }

        await using var read = _fixture.CreateContext();
        var saved = await read.Regions.SingleAsync();

        Assert.Equal("CA12", saved.PostcodeDistrict);
        Assert.Equal(retiredAt, saved.RetiredAt);
    }

    private static Region NewRegion(string sourceKey, string name) => new()
    {
        SourceKey = sourceKey,
        Name = name,
        Type = RegionType.Country,
        CentroidLat = 52.9,
        CentroidLng = -2.3,
    };
}
