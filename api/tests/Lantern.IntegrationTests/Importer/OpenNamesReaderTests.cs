using Lantern.Importer;
using Microsoft.Data.Sqlite;
using NetTopologySuite.Geometries;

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
                district_borough TEXT, region TEXT, country TEXT, postcode_district TEXT,
                geometry BLOB, county_unitary_uri TEXT, district_borough_uri TEXT)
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
            postcodeDistrict: "", countyUri: "", districtUri: null);

        var locality = Assert.Single(OpenNamesReader.ReadLocalities(_path));

        Assert.Null(locality.County);
        Assert.Null(locality.District);
        Assert.Null(locality.Region);
        Assert.Null(locality.PostcodeDistrict);
        Assert.Null(locality.CountyUri);
        Assert.Null(locality.DistrictUri);
    }

    [Fact]
    public void Filled_values_are_read_as_written()
    {
        Insert("osgb1", "Testville", "Town", county: "Testshire", district: "Test District",
            region: "Test Region", country: "Wales", postcodeDistrict: "TE1",
            easting: 123_456, northing: 234_567,
            countyUri: "http://example.test/county", districtUri: "http://example.test/district");

        var locality = Assert.Single(OpenNamesReader.ReadLocalities(_path));

        Assert.Equal(
            new OsLocality("osgb1", "Testville", "Town", "Testshire", "Test District",
                "Test Region", "Wales", "TE1", 123_456, 234_567,
                "http://example.test/county", "http://example.test/district"),
            locality);
    }

    [Fact]
    public void A_point_outside_the_grid_fails_the_read()
    {
        Insert("1", "Faraway", "Town", easting: 900_000);

        Assert.Throws<InvalidDataException>(
            () => OpenNamesReader.ReadLocalities(_path).ToList());
    }

    [Fact]
    public void A_geometry_in_another_CRS_fails_the_read()
    {
        Insert("1", "Elsewhere", "Town", srid: 4326);

        Assert.Throws<InvalidDataException>(
            () => OpenNamesReader.ReadLocalities(_path).ToList());
    }

    private void Insert(
        string id,
        string name,
        string localType,
        string? county = "Testshire",
        string? district = null,
        string? region = "Test Region",
        string country = "England",
        string? postcodeDistrict = "TE1",
        double easting = 400_000,
        double northing = 300_000,
        int srid = 27700,
        string? countyUri = null,
        string? districtUri = null)
    {
        using var connection = new SqliteConnection($"Data Source={_path}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO named_place
                (id, name1, local_type, county_unitary, district_borough, region, country,
                 postcode_district, geometry, county_unitary_uri, district_borough_uri)
            VALUES ($id, $name, $localType, $county, $district, $region, $country,
                    $postcode, $geometry, $countyUri, $districtUri)
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$name", name);
        command.Parameters.AddWithValue("$localType", localType);
        command.Parameters.AddWithValue("$county", (object?)county ?? DBNull.Value);
        command.Parameters.AddWithValue("$district", (object?)district ?? DBNull.Value);
        command.Parameters.AddWithValue("$region", (object?)region ?? DBNull.Value);
        command.Parameters.AddWithValue("$country", country);
        command.Parameters.AddWithValue("$postcode", (object?)postcodeDistrict ?? DBNull.Value);
        command.Parameters.AddWithValue("$geometry", PointBlob(easting, northing, srid));
        command.Parameters.AddWithValue("$countyUri", (object?)countyUri ?? DBNull.Value);
        command.Parameters.AddWithValue("$districtUri", (object?)districtUri ?? DBNull.Value);
        command.ExecuteNonQuery();
    }

    private static byte[] PointBlob(double x, double y, int srid) =>
        GeoPackageBlob.Create(new Point(x, y), srid);
}
