
namespace Lantern.Domain.Regions;

public class Region
{
    public int Id { get; init; }
    public required RegionType Type { get; init; }
    public required string SourceKey { get; init; }


    public required string Name { get; set; }
    // seed parent region with id, never the object
    public int? ParentRegionId { get; set; }
    public Region? ParentRegion { get; init; }
    public required double CentroidLat { get; set; }
    public required double CentroidLng { get; set; }
    public string? PostcodeDistrict { get; set; }
    public DateTimeOffset? RetiredAt { get; set; }
    public List<Region> ChildRegions { get; init; } = [];
}
