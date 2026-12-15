namespace Lantern.Importer;

public static class DesignationNames
{
    public static readonly IReadOnlyDictionary<string, string> Curated =
        new Dictionary<string, string>
        {
            ["national-park:1"] = "The Broads",
            ["national-park:2"] = "Dartmoor",
            ["national-park:3"] = "Exmoor",
            ["national-park:4"] = "The Lake District",
            ["national-park:5"] = "New Forest",
            ["national-park:6"] = "Northumberland National Park",
            ["national-park:7"] = "North York Moors",
            ["national-park:8"] = "Peak District",
            ["national-park:9"] = "Yorkshire Dales",
            ["national-park:10"] = "South Downs",

            ["national-landscape:1"] = "Arnside & Silverdale",
            ["national-landscape:2"] = "Blackdown Hills",
            ["national-landscape:3"] = "Cannock Chase",
            ["national-landscape:4"] = "Chichester Harbour",
            ["national-landscape:5"] = "Chilterns",
            ["national-landscape:6"] = "Cornwall National Landscape",
            ["national-landscape:7"] = "Cotswolds",
            ["national-landscape:8"] = "Cranborne Chase & West Wiltshire Downs",
            ["national-landscape:9"] = "Dedham Vale",
            ["national-landscape:10"] = "Dorset National Landscape",
            ["national-landscape:11"] = "East Devon",
            ["national-landscape:13"] = "Forest of Bowland",
            ["national-landscape:14"] = "High Weald",
            ["national-landscape:15"] = "Howardian Hills",
            ["national-landscape:16"] = "Isle of Wight National Landscape",
            ["national-landscape:17"] = "Isles of Scilly National Landscape",
            ["national-landscape:18"] = "Kent Downs",
            ["national-landscape:19"] = "Lincolnshire Wolds",
            ["national-landscape:20"] = "Malvern Hills",
            ["national-landscape:21"] = "Mendip Hills",
            ["national-landscape:22"] = "Nidderdale",
            ["national-landscape:23"] = "Norfolk Coast",
            ["national-landscape:24"] = "North Devon Coast",
            ["national-landscape:25"] = "North Pennines",
            ["national-landscape:26"] = "Northumberland Coast",
            ["national-landscape:27"] = "North Wessex Downs",
            ["national-landscape:28"] = "Quantock Hills",
            ["national-landscape:29"] = "Shropshire Hills",
            ["national-landscape:30"] = "Solway Coast",
            ["national-landscape:31"] = "South Devon",
            ["national-landscape:33"] = "Suffolk Coast & Heaths",
            ["national-landscape:34"] = "Surrey Hills",
            ["national-landscape:36"] = "Tamar Valley",
            ["national-landscape:37"] = "Wye Valley",
        };

    public static void Check(
        IReadOnlyCollection<Designation> designations,
        IReadOnlyDictionary<string, string> names)
    {
        var problems = new List<string>();
        var keys = designations.Select(designation => designation.SourceKey).ToHashSet();

        problems.AddRange(keys
            .Where(key => !names.ContainsKey(key))
            .Order()
            .Select(key => $"No display name for {key}."));

        problems.AddRange(names.Keys
            .Where(key => !keys.Contains(key))
            .Order()
            .Select(key => $"Display name given for unknown designation {key}."));

        problems.AddRange(names
            .Where(pair => string.IsNullOrWhiteSpace(pair.Value))
            .Select(pair => pair.Key)
            .Order()
            .Select(key => $"Display name for {key} is blank."));

        var clashes = designations
            .Where(designation => names.TryGetValue(designation.SourceKey, out var name)
                && !string.IsNullOrWhiteSpace(name))
            .GroupBy(designation =>
                (designation.Country, Name: names[designation.SourceKey].Trim().ToUpperInvariant()))
            .Where(group => group.Count() > 1);

        foreach (var clash in clashes)
        {
            var name = names[clash.First().SourceKey];
            var clashingKeys = string.Join(", ", clash.Select(d => d.SourceKey).Order());
            problems.Add(
                $"\"{name}\" is used more than once in {clash.Key.Country}: {clashingKeys}.");
        }

        if (problems.Count > 0)
        {
            throw new InvalidDataException(
                "Designation display names are not usable:" + Environment.NewLine
                + string.Join(Environment.NewLine, problems.Select(problem => "  " + problem)));
        }
    }
}
