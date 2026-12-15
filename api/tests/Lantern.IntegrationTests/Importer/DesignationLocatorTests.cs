using Lantern.Importer;
using NetTopologySuite.Geometries;

namespace Lantern.IntegrationTests.Importer;

public sealed class DesignationLocatorTests
{
    [Fact]
    public void A_point_inside_a_boundary_is_found()
    {
        var locator = new DesignationLocator([Make("a", Square(0, 0, 10, 10))]);

        var found = locator.Find(Locality(5, 5));

        Assert.Equal("a", found?.SourceKey);
    }

    [Fact]
    public void A_point_outside_every_boundary_finds_nothing()
    {
        var locator = new DesignationLocator([Make("a", Square(0, 0, 10, 10))]);

        Assert.Null(locator.Find(Locality(50, 50)));
    }

    [Fact]
    public void A_point_on_the_boundary_counts_as_inside()
    {
        var locator = new DesignationLocator([Make("a", Square(0, 0, 10, 10))]);

        Assert.Equal("a", locator.Find(Locality(10, 5))?.SourceKey);
    }

    [Fact]
    public void A_designation_in_another_country_is_ignored()
    {
        var locator = new DesignationLocator([Make("a", Square(0, 0, 10, 10), "England")]);

        Assert.Null(locator.Find(Locality(5, 5, "Wales")));
    }

    [Fact]
    public void A_point_inside_two_designations_fails_and_names_both()
    {
        var locator = new DesignationLocator(
        [
            Make("a", Square(0, 0, 10, 10)),
            Make("b", Square(5, 5, 15, 15)),
        ]);

        var exception = Assert.Throws<InvalidDataException>(() => locator.Find(Locality(7, 7)));

        Assert.Contains("a", exception.Message);
        Assert.Contains("b", exception.Message);
    }

    private static Designation Make(string key, Geometry boundary, string country = "England") =>
        new(DesignationKind.NationalPark, key, "SOURCE", country, boundary);

    private static OsLocality Locality(double easting, double northing, string country = "England") =>
        new("id", "Name", "Town", null, null, null, country, null, easting, northing);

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
