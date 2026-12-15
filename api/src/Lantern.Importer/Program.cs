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

var localities = OpenNamesReader.ReadLocalities(osPath).ToList();

if (localities.Count == 0)
{
    Console.Error.WriteLine("No Localities found. Is this the right file?");
    return 1;
}

var administrativeAreas = AdministrativeAreas.Build(localities);

AreaNames.CheckUnique(
    designations
        .Select(designation => new AreaName(
            designation.SourceKey,
            DesignationNames.Curated[designation.SourceKey],
            designation.Country))
        .Concat(administrativeAreas.Select(
            area => new AreaName(area.SourceKey, area.Name, area.Country))));

var locator = new DesignationLocator(designations);
var perDesignation = new Dictionary<string, int>();
var spotChecks = new HashSet<string> { "Windermere", "Bakewell", "Keswick", "Carlisle", "Hawes" };
var outside = 0;

foreach (var locality in localities.Take(3))
{
    Console.WriteLine(locality);
}

foreach (var locality in localities)
{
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
            ? $"no designation, {AdministrativeAreas.NameFor(locality)}"
            : DesignationNames.Curated[designation.SourceKey];

        Console.WriteLine($"Spot check: {locality.Name} ({locality.County}) -> {label}");
    }
}

Console.WriteLine($"Localities: {localities.Count:N0}");

foreach (var group in designations.GroupBy(designation => designation.Kind))
{
    Console.WriteLine($"{group.Key}: {group.Count()}");
}

Console.WriteLine($"Administrative Areas: {administrativeAreas.Count}");

foreach (var group in administrativeAreas.GroupBy(area => area.Country))
{
    Console.WriteLine($"  {group.Key}: {group.Count()}");
}

Console.WriteLine($"Outside any designation: {outside:N0}");

foreach (var pair in perDesignation.OrderByDescending(pair => pair.Value))
{
    Console.WriteLine($"  {DesignationNames.Curated[pair.Key]}: {pair.Value:N0}");
}

return 0;
