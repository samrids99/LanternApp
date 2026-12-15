namespace Lantern.Importer;

public enum RegionLevel
{
    Country,
    Area,
    Locality,
}

public sealed record PlannedRegion(
    string SourceKey,
    string Name,
    RegionLevel Level,
    string? ParentKey,
    string Country,
    string? PostcodeDistrict);

public static class RegionPlanner
{
    private const int MaxProblemsShown = 20;

    private static readonly string[] CountryNames = ["England", "Scotland", "Wales"];

    public static string CountryKey(string country) => $"country:{country.ToLowerInvariant()}";

    public static IReadOnlyList<PlannedRegion> Plan(
        IReadOnlyList<OsLocality> localities,
        IReadOnlyList<Designation> designations,
        IReadOnlyDictionary<string, string> designationNames,
        IReadOnlyList<AdministrativeArea> administrativeAreas)
    {
        DesignationNames.Check(designations, designationNames);

        AreaNames.CheckUnique(
            designations
                .Select(designation => new AreaName(
                    designation.SourceKey,
                    designationNames[designation.SourceKey],
                    designation.Country))
                .Concat(administrativeAreas.Select(
                    area => new AreaName(area.SourceKey, area.Name, area.Country))));

        var regions = new List<PlannedRegion>();

        regions.AddRange(CountryNames.Select(name => new PlannedRegion(
            CountryKey(name), name, RegionLevel.Country, null, name, null)));

        regions.AddRange(designations.Select(designation => new PlannedRegion(
            designation.SourceKey,
            designationNames[designation.SourceKey],
            RegionLevel.Area,
            CountryKey(designation.Country),
            designation.Country,
            null)));

        regions.AddRange(administrativeAreas.Select(area => new PlannedRegion(
            area.SourceKey, area.Name, RegionLevel.Area, CountryKey(area.Country), area.Country, null)));

        var locator = new DesignationLocator(designations);

        foreach (var locality in localities)
        {
            var parentKey =
                locator.Find(locality)?.SourceKey ?? AdministrativeAreas.KeyFor(locality);

            regions.Add(new PlannedRegion(
                locality.Id,
                locality.Name,
                RegionLevel.Locality,
                parentKey,
                locality.Country,
                locality.PostcodeDistrict));
        }

        Validate(regions);

        return regions;
    }

    public static void Validate(IReadOnlyList<PlannedRegion> regions)
    {
        var problems = new List<string>();
        var byKey = new Dictionary<string, PlannedRegion>();

        foreach (var region in regions)
        {
            if (!byKey.TryAdd(region.SourceKey, region))
            {
                problems.Add($"Duplicate key {region.SourceKey}.");
            }
        }

        foreach (var region in regions)
        {
            if (region.Level == RegionLevel.Country)
            {
                if (region.ParentKey is not null)
                {
                    problems.Add($"Country {region.SourceKey} must not have a parent.");
                }

                continue;
            }

            if (region.ParentKey is null || !byKey.TryGetValue(region.ParentKey, out var parent))
            {
                problems.Add(
                    $"{region.SourceKey} ({region.Name}) has no parent {region.ParentKey}.");
                continue;
            }

            var expectedLevel = region.Level == RegionLevel.Area
                ? RegionLevel.Country
                : RegionLevel.Area;

            if (parent.Level != expectedLevel)
            {
                problems.Add(
                    $"{region.SourceKey} ({region.Name}) has parent {parent.SourceKey} "
                    + $"which is a {parent.Level}, expected a {expectedLevel}.");
            }

            if (parent.Country != region.Country)
            {
                problems.Add(
                    $"{region.SourceKey} ({region.Name}) is in {region.Country} but its parent "
                    + $"{parent.SourceKey} is in {parent.Country}.");
            }
        }

        if (problems.Count == 0)
        {
            return;
        }

        var shown = problems.Take(MaxProblemsShown).Select(problem => "  " + problem).ToList();

        if (problems.Count > MaxProblemsShown)
        {
            shown.Add($"  ...and {problems.Count - MaxProblemsShown} more.");
        }

        throw new InvalidDataException(
            "The region plan is not valid:" + Environment.NewLine
            + string.Join(Environment.NewLine, shown));
    }
}
