using Lantern.Importer;
using Microsoft.Data.Sqlite;
using NetTopologySuite.Geometries;

namespace Lantern.IntegrationTests.Importer;

public sealed class DesignationReaderTests : IDisposable
{
    private readonly string _path =
        Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.gpkg");

    public DesignationReaderTests()
    {
        using var connection = new SqliteConnection($"Data Source={_path}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE gpkg_geometry_columns (
                table_name TEXT, column_name TEXT, geometry_type_name TEXT, srs_id INTEGER);
            INSERT INTO gpkg_geometry_columns
                VALUES ('test_layer', 'SHAPE', 'MULTIPOLYGON', 27700);
            CREATE TABLE test_layer (OBJECTID INTEGER, SHAPE BLOB, CODE, NAME TEXT);
            """;
        command.ExecuteNonQuery();
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        File.Delete(_path);
    }

    [Fact]
    public void A_numeric_code_becomes_part_of_the_source_key()
    {
        Insert(5, "Test Park", Square());

        var designation = Assert.Single(
            DesignationReader.Read(_path, DesignationKind.NationalPark, "England"));

        Assert.Equal("national-park:5", designation.SourceKey);
        Assert.Equal("Test Park", designation.SourceName);
        Assert.Equal("England", designation.Country);
        Assert.False(designation.Boundary.IsEmpty);
    }

    [Fact]
    public void A_text_code_becomes_part_of_the_source_key()
    {
        Insert("11", "Test Landscape", Square());

        var designation = Assert.Single(
            DesignationReader.Read(_path, DesignationKind.NationalLandscape, "England"));

        Assert.Equal("national-landscape:11", designation.SourceKey);
    }

    [Fact]
    public void An_invalid_boundary_fails_the_read()
    {
        Insert(1, "Bow Tie", BowTie());

        Assert.Throws<InvalidDataException>(
            () => DesignationReader.Read(_path, DesignationKind.NationalPark, "England").ToList());
    }

    [Fact]
    public void A_duplicate_code_fails_the_read()
    {
        Insert(1, "First", Square());
        Insert(1, "Second", Square());

        Assert.Throws<InvalidDataException>(
            () => DesignationReader.Read(_path, DesignationKind.NationalPark, "England").ToList());
    }

    private void Insert(object code, string name, Geometry boundary)
    {
        using var connection = new SqliteConnection($"Data Source={_path}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO test_layer (SHAPE, CODE, NAME) VALUES ($shape, $code, $name)
            """;
        command.Parameters.AddWithValue("$shape", GeoPackageBlob.Create(boundary, 27700));
        command.Parameters.AddWithValue("$code", code);
        command.Parameters.AddWithValue("$name", name);
        command.ExecuteNonQuery();
    }

    private static MultiPolygon Square() => new([new Polygon(new LinearRing(
    [
        new Coordinate(400_000, 300_000),
        new Coordinate(400_000, 310_000),
        new Coordinate(410_000, 310_000),
        new Coordinate(410_000, 300_000),
        new Coordinate(400_000, 300_000),
    ]))]);

    private static MultiPolygon BowTie() => new([new Polygon(new LinearRing(
    [
        new Coordinate(400_000, 300_000),
        new Coordinate(410_000, 310_000),
        new Coordinate(410_000, 300_000),
        new Coordinate(400_000, 310_000),
        new Coordinate(400_000, 300_000),
    ]))]);
}
