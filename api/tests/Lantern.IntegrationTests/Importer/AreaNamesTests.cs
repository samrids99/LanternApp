using Lantern.Importer;

namespace Lantern.IntegrationTests.Importer;

public sealed class AreaNamesTests
{
    [Fact]
    public void Unique_names_pass()
    {
        AreaNames.CheckUnique(
            [new AreaName("a", "Alpha", "England"), new AreaName("b", "Beta", "England")]);
    }

    [Fact]
    public void A_repeated_name_in_one_country_fails_and_names_both_keys()
    {
        var exception = Assert.Throws<InvalidDataException>(() => AreaNames.CheckUnique(
            [new AreaName("administrative:Wight", "Isle of Wight", "England"),
             new AreaName("national-landscape:16", "isle of wight", "England")]));

        Assert.Contains("administrative:Wight", exception.Message);
        Assert.Contains("national-landscape:16", exception.Message);
    }

    [Fact]
    public void The_same_name_in_different_countries_is_allowed()
    {
        AreaNames.CheckUnique(
            [new AreaName("a", "Wye Valley", "England"), new AreaName("b", "Wye Valley", "Wales")]);
    }
}
