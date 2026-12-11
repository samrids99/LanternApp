using Microsoft.Data.Sqlite;

namespace Lantern.Importer;

public static class OpenNamesReader
{
    private const string LocalitiesSql = """
        SELECT id, name1, local_type, county_unitary, district_borough,
               region, country, postcode_district
        FROM named_place
        WHERE local_type IN ('City', 'Town', 'Village')
        """;

    public static IEnumerable<OsLocality> ReadLocalities(string path)
    {
        using var connection = new SqliteConnection($"Data Source={path};Mode=ReadOnly");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = LocalitiesSql;

        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            yield return new OsLocality(
                Id: reader.GetString(0),
                Name: reader.GetString(1),
                LocalType: reader.GetString(2),
                County: GetOptionalString(reader, 3),
                District: GetOptionalString(reader, 4),
                Region: GetOptionalString(reader, 5),
                Country: reader.GetString(6),
                PostcodeDistrict: GetOptionalString(reader, 7));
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
}
