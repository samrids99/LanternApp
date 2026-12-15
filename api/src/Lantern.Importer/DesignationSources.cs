using NetTopologySuite.Geometries;

namespace Lantern.Importer;

public enum DesignationKind
{
    NationalPark,
    NationalLandscape,
}

public sealed record DesignationSource(DesignationKind Kind, string FileName, string Country);

public sealed record Designation(
    DesignationKind Kind,
    string SourceKey,
    string SourceName,
    string Country,
    Geometry Boundary);

public static class DesignationSources
{
    public static readonly IReadOnlyList<DesignationSource> All =
    [
        new(DesignationKind.NationalPark, "national-parks-england.gpkg", "England"),
        new(DesignationKind.NationalLandscape, "national-landscapes-england.gpkg", "England"),
    ];
}
