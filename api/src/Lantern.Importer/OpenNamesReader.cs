using Microsoft.Data.Sqlite;
using NetTopologySuite.Geometries;

namespace Lantern.Importer;

public static class OpenNamesReader
{
    private const string LocalitiesSql = """
        SELECT id, name1, local_type, county_unitary, district_borough,
        region, country, postcode_district, geometry,
        county_unitary_uri, district_borough_uri
        FROM named_place
        WHERE local_type IN ('City', 'Town', 'Village')
        """;

    private const int BritishNationalGrid = 27700;
    private const double MaxEasting = 700_000;
    private const double MaxNorthing = 1_300_000;

    public static IEnumerable<OsLocality> ReadLocalities(string path)
    {
        using var connection = new SqliteConnection($"Data Source={path};Mode=ReadOnly");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = LocalitiesSql;

        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
           var id = reader.GetString(0);
           var point = ReadPoint(id, reader.GetFieldValue<byte[]>(8));

           yield return new OsLocality(
               Id: id,
               Name: reader.GetString(1),
               LocalType: reader.GetString(2),
               County: GetOptionalString(reader, 3),
               District: GetOptionalString(reader, 4),
               Region: GetOptionalString(reader, 5),
               Country: reader.GetString(6),
               PostcodeDistrict: GetOptionalString(reader, 7),
               Easting: point.X,
               Northing: point.Y,
               CountyUri: GetOptionalString(reader, 9),
               DistrictUri: GetOptionalString(reader, 10));
        }
    }

    private static string? GetOptionalString(SqliteDataReader reader, int column)
    {
        if (reader.IsDBNull(column))
        {
            return null;
        }

        var value = reader.GetString(column);
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static Point ReadPoint(string id, byte[] blob)
{
    if (GeoPackageGeometry.Read(blob, BritishNationalGrid) is not Point point)
    {
        throw new InvalidDataException($"Place {id} is not a point.");
    }

    if (point.X is < 0 or > MaxEasting || point.Y is < 0 or > MaxNorthing)
    {
        throw new InvalidDataException(
            $"Place {id} is outside the British National Grid: {point.X}, {point.Y}.");
    }

    return point;
}
}
