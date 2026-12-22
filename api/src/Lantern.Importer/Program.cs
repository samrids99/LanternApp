using Lantern.Domain.Regions;
using Lantern.Importer;
using Lantern.Infrastructure;
using Lantern.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

var flags = args.Where(arg => arg.StartsWith("--")).ToHashSet();
var paths = args.Where(arg => !arg.StartsWith("--")).ToArray();
var knownFlags = new HashSet<string> { "--write", "--accept-drift" };

if (paths.Length != 2 || !flags.IsSubsetOf(knownFlags))
{
    Console.Error.WriteLine(
        "Usage: Lantern.Importer <path to opname_gb.gpkg> <designations folder> "
        + "[--write] [--accept-drift]");
    return 1;
}

var write = flags.Contains("--write");
var acceptDrift = flags.Contains("--accept-drift");
var osPath = paths[0];
var designationsFolder = paths[1];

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

try
{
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

    // The same connection string as the API: user secrets while developing,
    // environment variables (ConnectionStrings__Lantern) anywhere else.
    var configuration = new ConfigurationBuilder()
        .AddUserSecrets(typeof(RegionPlanner).Assembly)
        .AddEnvironmentVariables()
        .Build();

    var services = new ServiceCollection();
    services.AddInfrastructure(configuration);

    await using var provider = services.BuildServiceProvider();
    await using var scope = provider.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<LanternDbContext>();

    // Host and database only, never the password.
    var connection = new NpgsqlConnectionStringBuilder(configuration.GetConnectionString("Lantern")!);
    var target = $"{connection.Host}:{connection.Port}/{connection.Database}";

    Console.WriteLine();
    Console.WriteLine(write
        ? $"Writing to {target}"
        : $"Rehearsal against {target} (nothing will be saved)");

    var result = await RegionWriter.WriteAsync(
        db, plan, commit: write, acceptDrift: acceptDrift);

    PrintResult(result);
    Console.WriteLine(write
        ? "Committed."
        : "Rehearsal complete: nothing was saved. Run again with --write to save.");

    return 0;
}
catch (DriftException exception)
{
    PrintResult(exception.Result);
    Console.Error.WriteLine();
    Console.Error.WriteLine(exception.Message);
    Console.Error.WriteLine(
        "Nothing was saved. Check the data, or pass --accept-drift if the change is expected.");
    return 1;
}
catch (InvalidDataException exception)
{
    Console.Error.WriteLine(exception.Message);
    return 1;
}

static void PrintResult(WriteResult result)
{
    Console.WriteLine($"Added: {result.Added:N0}");
    Console.WriteLine($"Updated: {result.Updated:N0}");
    Console.WriteLine($"Unchanged: {result.Unchanged:N0}");
    Console.WriteLine($"Retired: {result.Retired:N0}");
    Console.WriteLine($"Reactivated: {result.Reactivated:N0}");
    Console.WriteLine($"Parent changes: {result.ParentChanges:N0}");
}
