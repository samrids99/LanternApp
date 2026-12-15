namespace Lantern.Importer;

public sealed record OsLocality(
    string Id,
    string Name,
    string LocalType,
    string? County,
    string? District,
    string? Region,
    string Country,
    string? PostcodeDistrict,
    double Easting,
    double Northing,
    string? CountyUri = null,
    string? DistrictUri = null);
