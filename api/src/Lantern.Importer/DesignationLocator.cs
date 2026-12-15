using NetTopologySuite.Geometries;
using NetTopologySuite.Geometries.Prepared;

namespace Lantern.Importer;

public sealed class DesignationLocator
{
    private readonly List<(Designation Designation, IPreparedGeometry Boundary)> _boundaries;

    public DesignationLocator(IEnumerable<Designation> designations)
    {
        _boundaries = designations
            .Select(designation => (
                Designation: designation,
                Boundary: PreparedGeometryFactory.Prepare(designation.Boundary)))
            .ToList();
    }

    public Designation? Find(OsLocality locality)
    {
        var point = new Point(locality.Easting, locality.Northing);

        var matches = _boundaries
            .Where(item =>
                string.Equals(
                    item.Designation.Country, locality.Country, StringComparison.OrdinalIgnoreCase)
                && item.Boundary.Intersects(point))
            .Select(item => item.Designation)
            .ToList();

        return matches.Count switch
        {
            0 => null,
            1 => matches[0],
            _ => throw new InvalidDataException(
                $"Locality {locality.Id} ({locality.Name}) is inside more than one designation: "
                + string.Join(", ", matches.Select(match => match.SourceKey).Order()) + "."),
        };
    }
}
