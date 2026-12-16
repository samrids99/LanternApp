using Lantern.Domain.Regions;

namespace Lantern.Importer;

public sealed record PlannedRegion(
    string SourceKey,
    string Name,
    RegionType Type,
    string? ParentKey,
    string Country,
    string? PostcodeDistrict,
    double CentroidLat,
    double CentroidLng);

public static class RegionPlanner
{
    private const int MaxProblemsShown = 20;
    private const double MinLatitude = 49.75;
    private const double MaxLatitude = 61.01;
    private const double MinLongitude = -9.01;
    private const double MaxLongitude = 2.01;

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

        var locator = new DesignationLocator(designations);
        var administrativeKeys = localities.Select(locality => AdministrativeAreas.KeyFor(locality)).ToList();
        var parentKeys = localities
            .Select((locality, i) => locator.Find(locality)?.SourceKey ?? administrativeKeys[i])
            .ToList();

        var localitiesByAdministrativeArea = localities
            .Zip(administrativeKeys)
            .ToLookup(pair => pair.Second, pair => pair.First);
        var localitiesByCountry = localities.ToLookup(locality => locality.Country);

        var regions = new List<PlannedRegion>();

        foreach (var name in CountryNames)
        {
            var (lat, lng) = MeanCentre(localitiesByCountry[name], $"country {name}");
            regions.Add(new PlannedRegion(
                CountryKey(name), name, RegionType.Country, null, name, null, lat, lng));
        }

        foreach (var designation in designations)
        {
            var centre = designation.Boundary.Centroid;
            var (lat, lng) = BritishNationalGrid.ToWgs84(centre.X, centre.Y);

            regions.Add(new PlannedRegion(
                designation.SourceKey,
                designationNames[designation.SourceKey],
                RegionType.Area,
                CountryKey(designation.Country),
                designation.Country,
                null,
                lat,
                lng));
        }

        foreach (var area in administrativeAreas)
        {
            var (lat, lng) = MeanCentre(localitiesByAdministrativeArea[area.SourceKey], area.SourceKey);

            regions.Add(new PlannedRegion(
                area.SourceKey, area.Name, RegionType.Area, CountryKey(area.Country),
                area.Country, null, lat, lng));
        }

        for (var i = 0; i < localities.Count; i++)
        {
            var locality = localities[i];
            var (lat, lng) = BritishNationalGrid.ToWgs84(locality.Easting, locality.Northing);

            regions.Add(new PlannedRegion(
                locality.Id,
                locality.Name,
                RegionType.Locality,
                parentKeys[i],
                locality.Country,
                locality.PostcodeDistrict,
                lat,
                lng));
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

            if (region.CentroidLat is < MinLatitude or > MaxLatitude
                || region.CentroidLng is < MinLongitude or > MaxLongitude)
            {
                problems.Add(
                    $"{region.SourceKey} ({region.Name}) has a centre outside the United "
                    + $"Kingdom: {region.CentroidLat}, {region.CentroidLng}.");
            }
        }

        foreach (var region in regions)
        {
            if (region.Type == RegionType.Country)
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

            var expectedType = region.Type == RegionType.Area
                ? RegionType.Country
                : RegionType.Area;

            if (parent.Type != expectedType)
            {
                problems.Add(
                    $"{region.SourceKey} ({region.Name}) has parent {parent.SourceKey} "
                    + $"which is a {parent.Type}, expected a {expectedType}.");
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

    private static (double Lat, double Lng) MeanCentre(
        IEnumerable<OsLocality> places, string description)
    {
        var list = places.ToList();

        if (list.Count == 0)
        {
            throw new InvalidDataException($"There are no Localities to find the centre of {description}.");
        }

        return BritishNationalGrid.ToWgs84(
            list.Average(place => place.Easting), list.Average(place => place.Northing));
    }
}
