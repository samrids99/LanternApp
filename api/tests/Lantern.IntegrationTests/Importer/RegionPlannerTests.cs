using Lantern.Importer;
using NetTopologySuite.Geometries;

namespace Lantern.IntegrationTests.Importer;

public sealed class RegionPlannerTests
{
    [Fact]
    public void The_plan_has_countries_areas_and_localities_with_the_right_parents()
    {
        var designation = new Designation(
            DesignationKind.NationalPark, "national-park:1", "SOURCE", "England",
            Square(0, 0, 10, 10));
        var names = new Dictionary<string, string> { ["national-park:1"] = "Test Park" };
        var localities = new[]
        {
            Locality("inside", "Testshire", 5, 5),
            Locality("outside", "Testshire", 50, 50),
        };

        var plan = RegionPlanner.Plan(
            localities, [designation], names, AdministrativeAreas.Build(localities));
        var byKey = plan.ToDictionary(region => region.SourceKey);

        Assert.Equal(3, plan.Count(region => region.Level == RegionLevel.Country));
        Assert.Equal(2, plan.Count(region => region.Level == RegionLevel.Area));
        Assert.Equal("national-park:1", byKey["inside"].ParentKey);
        Assert.Equal("administrative:uri:Testshire", byKey["outside"].ParentKey);
        Assert.Equal("country:england", byKey["national-park:1"].ParentKey);
    }

    [Fact]
    public void A_designation_in_an_unknown_country_fails()
    {
        var designation = new Designation(
            DesignationKind.NationalPark, "national-park:1", "SOURCE", "Narnia",
            Square(0, 0, 10, 10));
        var names = new Dictionary<string, string> { ["national-park:1"] = "Test Park" };

        Assert.Throws<InvalidDataException>(
            () => RegionPlanner.Plan([], [designation], names, []));
    }

    [Fact]
    public void A_duplicate_key_fails()
    {
        var exception = Assert.Throws<InvalidDataException>(() => RegionPlanner.Validate(
        [
            Region("country:england", RegionLevel.Country, null),
            Region("a", RegionLevel.Area, "country:england"),
            Region("a", RegionLevel.Area, "country:england"),
        ]));

        Assert.Contains("Duplicate key a", exception.Message);
    }

    [Fact]
    public void A_missing_parent_fails()
    {
        var exception = Assert.Throws<InvalidDataException>(() => RegionPlanner.Validate(
        [
            Region("country:england", RegionLevel.Country, null),
            Region("a", RegionLevel.Area, "country:nowhere"),
        ]));

        Assert.Contains("country:nowhere", exception.Message);
    }

    [Fact]
    public void A_parent_in_another_country_fails()
    {
        var exception = Assert.Throws<InvalidDataException>(() => RegionPlanner.Validate(
        [
            Region("country:england", RegionLevel.Country, null, "England"),
            Region("a", RegionLevel.Area, "country:england", "England"),
            Region("l", RegionLevel.Locality, "a", "Wales"),
        ]));

        Assert.Contains("Wales", exception.Message);
    }

    [Fact]
    public void A_locality_directly_under_a_country_fails()
    {
        Assert.Throws<InvalidDataException>(() => RegionPlanner.Validate(
        [
            Region("country:england", RegionLevel.Country, null),
            Region("l", RegionLevel.Locality, "country:england"),
        ]));
    }

    private static PlannedRegion Region(
        string key, RegionLevel level, string? parentKey, string country = "England") =>
        new(key, key, level, parentKey, country, null);

    private static OsLocality Locality(string id, string county, double easting, double northing) =>
        new(id, "Name", "Town", county, null, null, "England", "TE1", easting, northing,
            $"uri:{county}");

    private static Polygon Square(double x0, double y0, double x1, double y1) =>
        new(new LinearRing(
        [
            new Coordinate(x0, y0),
            new Coordinate(x0, y1),
            new Coordinate(x1, y1),
            new Coordinate(x1, y0),
            new Coordinate(x0, y0),
        ]));
}
