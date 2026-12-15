using Lantern.Importer;
using NetTopologySuite.Geometries;

namespace Lantern.IntegrationTests.Importer;

public sealed class DesignationNamesTests
{
    [Fact]
    public void Complete_names_pass()
    {
        var designations = new[] { Make("national-park:1"), Make("national-park:2") };
        var names = Names(("national-park:1", "Alpha"), ("national-park:2", "Beta"));

        DesignationNames.Check(designations, names);
    }

    [Fact]
    public void A_designation_without_a_display_name_fails()
    {
        var designations = new[] { Make("national-park:1"), Make("national-park:2") };
        var names = Names(("national-park:1", "Alpha"));

        var exception = Assert.Throws<InvalidDataException>(
            () => DesignationNames.Check(designations, names));

        Assert.Contains("national-park:2", exception.Message);
    }

    [Fact]
    public void A_display_name_for_an_unknown_designation_fails()
    {
        var designations = new[] { Make("national-park:1") };
        var names = Names(("national-park:1", "Alpha"), ("national-park:9", "Stale"));

        var exception = Assert.Throws<InvalidDataException>(
            () => DesignationNames.Check(designations, names));

        Assert.Contains("national-park:9", exception.Message);
    }

    [Fact]
    public void Two_designations_with_the_same_name_in_one_country_fail()
    {
        var designations = new[] { Make("national-park:1"), Make("national-landscape:1") };
        var names = Names(("national-park:1", "Cornwall"), ("national-landscape:1", "cornwall"));

        Assert.Throws<InvalidDataException>(
            () => DesignationNames.Check(designations, names));
    }

    [Fact]
    public void The_same_name_in_different_countries_is_allowed()
    {
        var designations = new[]
        {
            Make("national-landscape:1", "England"),
            Make("national-landscape:2", "Wales"),
        };
        var names = Names(("national-landscape:1", "Wye Valley"), ("national-landscape:2", "Wye Valley"));

        DesignationNames.Check(designations, names);
    }

    private static Designation Make(string key, string country = "England") =>
        new(DesignationKind.NationalPark, key, "SOURCE", country, new Point(0, 0));

    private static Dictionary<string, string> Names(params (string Key, string Name)[] entries) =>
        entries.ToDictionary(entry => entry.Key, entry => entry.Name);
}
