using Lantern.Importer;

namespace Lantern.IntegrationTests.Importer;

public sealed class AdministrativeAreasTests
{
    [Fact]
    public void A_county_names_the_area_and_its_uri_is_the_key()
    {
        var area = Assert.Single(AdministrativeAreas.Build([Locality("Testshire", null)]));

        Assert.Equal("Testshire", area.Name);
        Assert.Equal("administrative:uri:Testshire", area.SourceKey);
        Assert.Equal("England", area.Country);
    }

    [Fact]
    public void A_district_names_the_area_when_there_is_no_county()
    {
        var area = Assert.Single(AdministrativeAreas.Build([Locality(null, "Testborough")]));

        Assert.Equal("Testborough", area.Name);
        Assert.Equal("administrative:uri:Testborough", area.SourceKey);
    }

    [Fact]
    public void Localities_in_the_same_area_give_one_area()
    {
        var areas = AdministrativeAreas.Build(
            [Locality("Testshire", null), Locality("Testshire", null), Locality("Testshire", "X")]);

        Assert.Single(areas);
    }

    [Fact]
    public void A_locality_with_no_county_or_district_fails()
    {
        var exception = Assert.Throws<InvalidDataException>(
            () => AdministrativeAreas.Build([Locality(null, null, id: "osgb99")]));

        Assert.Contains("osgb99", exception.Message);
    }

    [Fact]
    public void A_county_without_a_uri_fails()
    {
        var locality = new OsLocality(
            "osgb7", "Name", "Town", "Testshire", null, null, "England", null, 0, 0);

        var exception = Assert.Throws<InvalidDataException>(
            () => AdministrativeAreas.Build([locality]));

        Assert.Contains("osgb7", exception.Message);
    }

    [Fact]
    public void One_uri_in_two_countries_fails()
    {
        var exception = Assert.Throws<InvalidDataException>(
            () => AdministrativeAreas.Build(
                [Locality("Testshire", null, "England"), Locality("Testshire", null, "Wales")]));

        Assert.Contains("Testshire", exception.Message);
    }

    [Fact]
    public void One_uri_with_two_names_fails()
    {
        Assert.Throws<InvalidDataException>(() => AdministrativeAreas.Build(
        [
            Locality("Old Name", null, countyUri: "uri:same"),
            Locality("New Name", null, countyUri: "uri:same"),
        ]));
    }

    [Fact]
    public void The_same_name_with_different_uris_gives_two_areas()
    {
        var areas = AdministrativeAreas.Build(
        [
            Locality("Newport", null, "England", countyUri: "uri:newport-england"),
            Locality("Newport", null, "Wales", countyUri: "uri:newport-wales"),
        ]);

        Assert.Equal(2, areas.Count);
    }

    [Fact]
    public void Areas_are_sorted_by_country_then_name()
    {
        var areas = AdministrativeAreas.Build(
        [
            Locality("Zed", null, "England"),
            Locality("Alpha", null, "Wales"),
            Locality("Beta", null, "England"),
        ]);

        Assert.Equal(new[] { "Beta", "Zed", "Alpha" }, areas.Select(area => area.Name));
    }

    private static OsLocality Locality(
        string? county,
        string? district,
        string country = "England",
        string id = "id",
        string? countyUri = null,
        string? districtUri = null) =>
        new(id, "Name", "Town", county, district, null, country, null, 0, 0,
            countyUri ?? (county is null ? null : $"uri:{county}"),
            districtUri ?? (district is null ? null : $"uri:{district}"));
}
