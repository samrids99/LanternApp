namespace Lantern.Importer;

public sealed record AreaName(string Key, string Name, string Country);

public static class AreaNames
{
    public static void CheckUnique(IEnumerable<AreaName> areas)
    {
        var clashes = areas
            .GroupBy(area => (area.Country, Name: area.Name.Trim().ToUpperInvariant()))
            .Where(group => group.Count() > 1)
            .OrderBy(group => group.Key.Country)
            .ThenBy(group => group.Key.Name)
            .ToList();

        if (clashes.Count == 0)
        {
            return;
        }

        var lines = clashes.Select(group =>
            $"  \"{group.First().Name}\" is used more than once in {group.Key.Country}: "
            + string.Join(", ", group.Select(area => area.Key).Order()) + ".");

        throw new InvalidDataException(
            "Area names are not unique:" + Environment.NewLine
            + string.Join(Environment.NewLine, lines));
    }
}
