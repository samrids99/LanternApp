using Lantern.Importer;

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

var count = 0;

foreach (var locality in OpenNamesReader.ReadLocalities(path))
{
    if (count < 3)
    {
        Console.WriteLine(locality);
    }

    count++;
}

if (count == 0)
{
    Console.Error.WriteLine("No Localities found. Is this the right file?");
    return 1;
}

Console.WriteLine($"Localities: {count:N0}");
return 0;
