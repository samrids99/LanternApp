using Lantern.Importer;
using Microsoft.Data.Sqlite;

namespace Lantern.IntegrationTests.Importer;

public sealed class OpenNamesReaderTests : IDisposable
{
    private readonly string _path =
        Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.gpkg");

    public OpenNamesReaderTests()
    {
        using var connection = new SqliteConnection($"Data Source={_path}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE named_place (
                id TEXT, name1 TEXT, local_type TEXT, county_unitary TEXT,
                district_borough TEXT, region TEXT, country TEXT, postcode_district TEXT)
            """;
        command.ExecuteNonQuery();
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        File.Delete(_path);
    }

    [Fact]
    public void Only_cities_towns_and_villages_are_read()
    {
        Insert("1", "Cityville", "City");
        Insert("2", "Townsend", "Town");
        Insert("3", "Villageton", "Village");
        Insert("4", "Hamletby", "Hamlet");
        Insert("5", "Suburbia", "Suburban Area");
        Insert("6", "Elsewhere", "Other Settlement");

        var names = OpenNamesReader.ReadLocalities(_path)
            .Select(locality => locality.Name)
            .Order()
            .ToList();

        Assert.Equal(new[] { "Cityville", "Townsend", "Villageton" }, names);
    }

    [Fact]
    public void Null_and_empty_optional_values_are_read_as_null()
    {
        Insert("1", "Nowhere", "Village", county: null, district: "", region: null,
            postcodeDistrict: "");

        var locality = Assert.Single(OpenNamesReader.ReadLocalities(_path));

        Assert.Null(locality.County);
        Assert.Null(locality.District);
        Assert.Null(locality.Region);
        Assert.Null(locality.PostcodeDistrict);
    }

    [Fact]
    public void Filled_values_are_read_as_written()
    {
        Insert("osgb1", "Testville", "Town", county: "Testshire", district: "Test District",
            region: "Test Region", country: "Wales", postcodeDistrict: "TE1");

        var locality = Assert.Single(OpenNamesReader.ReadLocalities(_path));

        Assert.Equal(
            new OsLocality("osgb1", "Testville", "Town", "Testshire", "Test District",
                "Test Region", "Wales", "TE1"),
            locality);
    }

    private void Insert(
        string id,
        string name,
        string localType,
        string? county = "Testshire",
        string? district = null,
        string? region = "Test Region",
        string country = "England",
        string? postcodeDistrict = "TE1")
    {
        using var connection = new SqliteConnection($"Data Source={_path}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO named_place
            VALUES ($id, $name, $localType, $county, $district, $region, $country, $postcode)
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$name", name);
        command.Parameters.AddWithValue("$localType", localType);
        command.Parameters.AddWithValue("$county", (object?)county ?? DBNull.Value);
        command.Parameters.AddWithValue("$district", (object?)district ?? DBNull.Value);
        command.Parameters.AddWithValue("$region", (object?)region ?? DBNull.Value);
        command.Parameters.AddWithValue("$country", country);
        command.Parameters.AddWithValue("$postcode", (object?)postcodeDistrict ?? DBNull.Value);
        command.ExecuteNonQuery();
    }
}
