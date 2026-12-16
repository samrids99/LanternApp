using Lantern.Domain.Regions;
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
            Square(400_000, 300_000, 410_000, 310_000));
        var names = new Dictionary<string, string> { ["national-park:1"] = "Test Park" };
        var localities = new[]
        {
            Locality("inside", "Testshire", 405_000, 305_000),
            Locality("outside", "Testshire", 450_000, 350_000),
            Locality("scotland", "Testland", 300_000, 700_000, "Scotland"),
            Locality("wales", "Testwales", 300_000, 250_000, "Wales"),
        };

        var plan = RegionPlanner.Plan(
            localities, [designation], names, AdministrativeAreas.Build(localities));
        var byKey = plan.ToDictionary(region => region.SourceKey);

        Assert.Equal(3, plan.Count(region => region.Type == RegionType.Country));
        Assert.Equal(4, plan.Count(region => region.Type == RegionType.Area));
        Assert.Equal("national-park:1", byKey["inside"].ParentKey);
        Assert.Equal("administrative:uri:Testshire", byKey["outside"].ParentKey);
        Assert.Equal("country:england", byKey["national-park:1"].ParentKey);
    }

    [Fact]
    public void Every_region_gets_a_centre_inside_the_united_kingdom()
    {
        var localities = LocalitiesInAllCountries();

        var plan = RegionPlanner.Plan(
            localities, [], new Dictionary<string, string>(), AdministrativeAreas.Build(localities));

        Assert.All(plan, region =>
        {
            Assert.InRange(region.CentroidLat, 49.75, 61.01);
            Assert.InRange(region.CentroidLng, -9.01, 2.01);
        });
    }

    [Fact]
    public void A_country_with_no_localities_fails()
    {
        var localities = new[] { Locality("a", "Testshire", 400_000, 300_000) };

        Assert.Throws<InvalidDataException>(() => RegionPlanner.Plan(
            localities, [], new Dictionary<string, string>(), AdministrativeAreas.Build(localities)));
    }

    [Fact]
    public void A_designation_in_an_unknown_country_fails()
    {
        var designation = new Designation(
            DesignationKind.NationalPark, "national-park:1", "SOURCE", "Narnia",
            Square(400_000, 300_000, 410_000, 310_000));
        var names = new Dictionary<string, string> { ["national-park:1"] = "Test Park" };
        var localities = LocalitiesInAllCountries();

        Assert.Throws<InvalidDataException>(() => RegionPlanner.Plan(
            localities, [designation], names, AdministrativeAreas.Build(localities)));
    }

    [Fact]
    public void A_duplicate_key_fails()
    {
        var exception = Assert.Throws<InvalidDataException>(() => RegionPlanner.Validate(
        [
            Region("country:england", RegionType.Country, null),
            Region("a", RegionType.Area, "country:england"),
            Region("a", RegionType.Area, "country:england"),
        ]));

        Assert.Contains("Duplicate key a", exception.Message);
    }

    [Fact]
    public void A_missing_parent_fails()
    {
        var exception = Assert.Throws<InvalidDataException>(() => RegionPlanner.Validate(
        [
            Region("country:england", RegionType.Country, null),
            Region("a", RegionType.Area, "country:nowhere"),
        ]));

        Assert.Contains("country:nowhere", exception.Message);
    }

    [Fact]
    public void A_parent_in_another_country_fails()
    {
        var exception = Assert.Throws<InvalidDataException>(() => RegionPlanner.Validate(
        [
            Region("country:england", RegionType.Country, null, "England"),
            Region("a", RegionType.Area, "country:england", "England"),
            Region("l", RegionType.Locality, "a", "Wales"),
        ]));

        Assert.Contains("Wales", exception.Message);
    }

    [Fact]
    public void A_locality_directly_under_a_country_fails()
    {
        Assert.Throws<InvalidDataException>(() => RegionPlanner.Validate(
        [
            Region("country:england", RegionType.Country, null),
            Region("l", RegionType.Locality, "country:england"),
        ]));
    }

    [Fact]
    public void A_centre_outside_the_united_kingdom_fails()
    {
        var exception = Assert.Throws<InvalidDataException>(() => RegionPlanner.Validate(
        [
            new PlannedRegion(
                "country:england", "England", RegionType.Country, null, "England", null, 10, 10),
        ]));

        Assert.Contains("country:england", exception.Message);
    }

    [Fact]
    public void An_administrative_area_whose_localities_are_all_in_a_designation_still_gets_a_centre()
    {
        var designation = new Designation(
            DesignationKind.NationalPark, "national-park:1", "SOURCE", "England",
            Square(400_000, 300_000, 410_000, 310_000));
        var names = new Dictionary<string, string> { ["national-park:1"] = "Test Park" };
        var localities = new[]
        {
            Locality("inside", "Testshire", 405_000, 305_000),
            Locality("s", "Testland", 300_000, 700_000, "Scotland"),
            Locality("w", "Testwales", 300_000, 250_000, "Wales"),
        };

        var plan = RegionPlanner.Plan(
            localities, [designation], names, AdministrativeAreas.Build(localities));

        var area = plan.Single(region => region.SourceKey == "administrative:uri:Testshire");
        Assert.InRange(area.CentroidLat, 49.75, 61.01);
    }

    private static PlannedRegion Region(
        string key, RegionType type, string? parentKey, string country = "England") =>
        new(key, key, type, parentKey, country, null, 54, -2);

    private static OsLocality[] LocalitiesInAllCountries() =>
    [
        Locality("e", "Testshire", 400_000, 300_000),
        Locality("s", "Testland", 300_000, 700_000, "Scotland"),
        Locality("w", "Testwales", 300_000, 250_000, "Wales"),
    ];

    private static OsLocality Locality(
        string id, string county, double easting, double northing, string country = "England") =>
        new(id, "Name", "Town", county, null, null, country, "TE1", easting, northing,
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
