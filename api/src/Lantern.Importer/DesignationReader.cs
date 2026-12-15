using System.Globalization;
using Microsoft.Data.Sqlite;
using NetTopologySuite.Geometries;

namespace Lantern.Importer;

public static class DesignationReader
{
    private const int BritishNationalGrid = 27700;

    public static IEnumerable<Designation> Read(string path, DesignationKind kind, string country)
    {
        using var connection = new SqliteConnection($"Data Source={path};Mode=ReadOnly");
        connection.Open();

        var (table, geometryColumn) = FindLayer(connection, path);

        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT CODE, NAME, {Quote(geometryColumn)} FROM {Quote(table)}";

        var seenKeys = new HashSet<string>();

        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var code = Convert.ToString(reader.GetValue(0), CultureInfo.InvariantCulture);

            if (string.IsNullOrWhiteSpace(code))
            {
                throw new InvalidDataException($"A designation in {path} has no CODE.");
            }

            var key = $"{KeyPrefix(kind)}:{code.Trim()}";

            if (!seenKeys.Add(key))
            {
                throw new InvalidDataException($"Duplicate source key {key} in {path}.");
            }

            var boundary = GeoPackageGeometry.Read(
                reader.GetFieldValue<byte[]>(2), BritishNationalGrid);

            if (boundary is not (Polygon or MultiPolygon))
            {
                throw new InvalidDataException($"Boundary for {key} is not a polygon.");
            }

            if (!boundary.IsValid)
            {
                throw new InvalidDataException($"Boundary for {key} is not a valid polygon.");
            }

            yield return new Designation(kind, key, reader.GetString(1).Trim(), country, boundary);
        }
    }

    private static (string Table, string GeometryColumn) FindLayer(
        SqliteConnection connection, string path)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT table_name, column_name FROM gpkg_geometry_columns";

        var layers = new List<(string Table, string Column)>();

        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            layers.Add((reader.GetString(0), reader.GetString(1)));
        }

        return layers.Count == 1
            ? layers[0]
            : throw new InvalidDataException(
                $"Expected one layer in {path} but found {layers.Count}.");
    }

    private static string KeyPrefix(DesignationKind kind) => kind switch
    {
        DesignationKind.NationalPark => "national-park",
        DesignationKind.NationalLandscape => "national-landscape",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    private static string Quote(string identifier) =>
        $"\"{identifier.Replace("\"", "\"\"")}\"";
}
