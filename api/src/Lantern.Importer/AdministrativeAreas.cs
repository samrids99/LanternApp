namespace Lantern.Importer;

public sealed record AdministrativeArea(string SourceKey, string Name, string Country);

public static class AdministrativeAreas
{
    public static string NameFor(OsLocality locality) => IdentityFor(locality).Name;

    public static string KeyFor(OsLocality locality) => IdentityFor(locality).Key;

    public static IReadOnlyList<AdministrativeArea> Build(IEnumerable<OsLocality> localities)
    {
        var byKey = new Dictionary<string, (string Name, HashSet<string> Countries)>();
        var problems = new HashSet<string>();

        foreach (var locality in localities)
        {
            var (name, key) = IdentityFor(locality);

            if (!byKey.TryGetValue(key, out var entry))
            {
                entry = (name, new HashSet<string>());
                byKey[key] = entry;
            }
            else if (entry.Name != name)
            {
                problems.Add($"{key} is named both \"{entry.Name}\" and \"{name}\".");
            }

            entry.Countries.Add(locality.Country);
        }

        foreach (var (key, entry) in byKey.Where(pair => pair.Value.Countries.Count > 1))
        {
            problems.Add(
                $"{key} (\"{entry.Name}\") has places in more than one country: "
                + string.Join(", ", entry.Countries.Order()) + ".");
        }

        if (problems.Count > 0)
        {
            throw new InvalidDataException(
                "Administrative Areas are not consistent:" + Environment.NewLine
                + string.Join(Environment.NewLine, problems.Order().Select(p => "  " + p)));
        }

        return byKey
            .Select(pair => new AdministrativeArea(
                pair.Key, pair.Value.Name, pair.Value.Countries.Single()))
            .OrderBy(area => area.Country)
            .ThenBy(area => area.Name)
            .ToList();
    }

    private static (string Name, string Key) IdentityFor(OsLocality locality)
    {
        if (locality.County is not null)
        {
            return (locality.County, KeyFromUri(locality, locality.CountyUri, "county or unitary"));
        }

        if (locality.District is not null)
        {
            return (locality.District, KeyFromUri(locality, locality.DistrictUri, "district"));
        }

        throw new InvalidDataException(
            $"Locality {locality.Id} ({locality.Name}) has neither a county or unitary "
            + "nor a district.");
    }

    private static string KeyFromUri(OsLocality locality, string? uri, string what) =>
        uri is null
            ? throw new InvalidDataException(
                $"Locality {locality.Id} ({locality.Name}) has a {what} but no {what} URI.")
            : $"administrative:{uri}";
}
