using System.Buffers.Binary;
using NetTopologySuite.Geometries;
using NetTopologySuite.IO;

namespace Lantern.IntegrationTests.Importer;

internal static class GeoPackageBlob
{
    public static byte[] Create(Geometry geometry, int srid)
    {
        var wkb = new WKBWriter(ByteOrder.LittleEndian).Write(geometry);
        var header = new byte[] { 0x47, 0x50, 0, 0b0000_0001, 0, 0, 0, 0 };
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(4), srid);
        return [.. header, .. wkb];
    }
}
