using Lantern.Domain.Regions;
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

var localities = OpenNamesReader.ReadLocalities(osPath).ToList();

if (localities.Count == 0)
{
    Console.Error.WriteLine("No Localities found. Is this the right file?");
    return 1;
}

var administrativeAreas = AdministrativeAreas.Build(localities);

var plan = RegionPlanner.Plan(
    localities, designations, DesignationNames.Curated, administrativeAreas);

var byKey = plan.ToDictionary(region => region.SourceKey);
var designationKeys = designations.Select(designation => designation.SourceKey).ToHashSet();
var localityRegions = plan.Where(region => region.Type == RegionType.Locality).ToList();
var spotChecks = new HashSet<string> { "Windermere", "Bakewell", "Keswick", "Carlisle", "Hawes" };

foreach (var type in Enum.GetValues<RegionType>())
{
    Console.WriteLine($"{type}: {plan.Count(region => region.Type == type):N0}");
}

Console.WriteLine(
    "Localities in a designation: "
    + $"{localityRegions.Count(region => designationKeys.Contains(region.ParentKey!)):N0}");
Console.WriteLine(
    "Localities in an administrative Area: "
    + $"{localityRegions.Count(region => !designationKeys.Contains(region.ParentKey!)):N0}");

foreach (var country in plan.Where(region => region.Type == RegionType.Country))
{
    Console.WriteLine(
        $"Centre of {country.Name}: {country.CentroidLat:F3}, {country.CentroidLng:F3}");
}

foreach (var region in localityRegions.Where(region => spotChecks.Contains(region.Name)))
{
    var area = byKey[region.ParentKey!];
    Console.WriteLine(
        $"Spot check: {region.Name} ({region.PostcodeDistrict}) -> {area.Name}, {region.Country} "
        + $"[{region.CentroidLat:F4}, {region.CentroidLng:F4}]");
}

Console.WriteLine("Areas with the most Localities:");

foreach (var group in localityRegions
    .GroupBy(region => region.ParentKey!)
    .OrderByDescending(group => group.Count())
    .Take(10))
{
    var area = byKey[group.Key];
    Console.WriteLine(
        $"  {area.Name}: {group.Count():N0} [{area.CentroidLat:F3}, {area.CentroidLng:F3}]");
}

return 0;
