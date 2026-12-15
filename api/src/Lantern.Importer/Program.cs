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

var designations = DesignationSources.All
    .SelectMany(source => DesignationReader.Read(
        Path.Combine(designationsFolder, source.FileName), source.Kind, source.Country))
    .ToList();

DesignationNames.Check(designations, DesignationNames.Curated);

var locator = new DesignationLocator(designations);
var perDesignation = new Dictionary<string, int>();
var spotChecks = new HashSet<string> { "Windermere", "Bakewell", "Keswick", "Carlisle", "Hawes" };
var count = 0;
var outside = 0;

foreach (var locality in OpenNamesReader.ReadLocalities(osPath))
{
    if (count < 3)
    {
        Console.WriteLine(locality);
    }

    var designation = locator.Find(locality);

    if (designation is null)
    {
        outside++;
    }
    else
    {
        perDesignation[designation.SourceKey] =
            perDesignation.GetValueOrDefault(designation.SourceKey) + 1;
    }

    if (spotChecks.Contains(locality.Name))
    {
        var label = designation is null
            ? "no designation"
            : DesignationNames.Curated[designation.SourceKey];

        Console.WriteLine($"Spot check: {locality.Name} ({locality.County}) -> {label}");
    }

    count++;
}

if (count == 0)
{
    Console.Error.WriteLine("No Localities found. Is this the right file?");
    return 1;
}

Console.WriteLine($"Localities: {count:N0}");

foreach (var group in designations.GroupBy(designation => designation.Kind))
{
    Console.WriteLine($"{group.Key}: {group.Count()}");
}

Console.WriteLine($"Outside any designation: {outside:N0}");

foreach (var pair in perDesignation.OrderByDescending(pair => pair.Value))
{
    Console.WriteLine($"  {DesignationNames.Curated[pair.Key]}: {pair.Value:N0}");
}

return 0;
