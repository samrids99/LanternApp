using Lantern.Importer;

if (args.Length != 2)
{
    Console.Error.WriteLine(
        "Usage: Lantern.Importer <path to opname_gb.gpkg> <designations folder>");
    return 1;
}

var osPath = args[0];
var designationsFolder = args[1];

if (!File.Exists(osPath))
{
    Console.Error.WriteLine($"File not found: {osPath}");
    return 1;
}

var missing = DesignationSources.All
    .Select(source => Path.Combine(designationsFolder, source.FileName))
    .Where(file => !File.Exists(file))
    .ToList();

if (missing.Count > 0)
{
    Console.Error.WriteLine("Missing designation files:");

    foreach (var file in missing)
    {
        Console.Error.WriteLine($"  {file}");
    }

    return 1;
}

var count = 0;

foreach (var locality in OpenNamesReader.ReadLocalities(osPath))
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

var designations = DesignationSources.All
    .SelectMany(source => DesignationReader.Read(
        Path.Combine(designationsFolder, source.FileName), source.Kind, source.Country))
    .ToList();

DesignationNames.Check(designations, DesignationNames.Curated);

foreach (var designation in designations.Take(3))
{
    Console.WriteLine(
        $"{designation.SourceKey} -> {DesignationNames.Curated[designation.SourceKey]}");
}

foreach (var group in designations.GroupBy(designation => designation.Kind))
{
    Console.WriteLine($"{group.Key}: {group.Count()}");
}

return 0;
