using Microsoft.Data.Sqlite;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: Lantern.Importer <path to opname_gb.gpkg>");
    return 1;
}

var path = args[0];

if (!File.Exists(path))
{
    Console.Error.WriteLine($"File not found: {path}");
    return 1;
}

using var connection = new SqliteConnection($"Data Source={path};Mode=ReadOnly");
connection.Open();

using var command = connection.CreateCommand();
command.CommandText = """
    SELECT COUNT(*)
    FROM named_place
    WHERE local_type IN ('City', 'Town', 'Village')
    """;

var count = Convert.ToInt64(command.ExecuteScalar());

if (count == 0)
{
    Console.Error.WriteLine("No Localities found. Is this the right file?");
    return 1;
}

Console.WriteLine($"Localities: {count:N0}");
return 0;
