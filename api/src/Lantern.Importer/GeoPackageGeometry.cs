using System.Buffers.Binary;
using NetTopologySuite.Geometries;
using NetTopologySuite.IO;

namespace Lantern.Importer;

public static class GeoPackageGeometry
{
    private const int HeaderBytes = 8;
    private static readonly int[] EnvelopeBytes = [0, 32, 48, 48, 64];

    public static Geometry Read(byte[] blob, int expectedSrid)
    {
        if (blob.Length < HeaderBytes || blob[0] != (byte)'G' || blob[1] != (byte)'P')
        {
            throw new InvalidDataException("Not a GeoPackage geometry blob.");
        }

        var flags = blob[3];
        var littleEndian = (flags & 0b0000_0001) != 0;
        var envelopeCode = (flags >> 1) & 0b111;
        var isEmpty = (flags & 0b0001_0000) != 0;

        if (envelopeCode >= EnvelopeBytes.Length)
        {
            throw new InvalidDataException($"Unknown envelope code {envelopeCode}.");
        }

        if (isEmpty)
        {
            throw new InvalidDataException("Geometry is empty.");
        }

        var srid = littleEndian
            ? BinaryPrimitives.ReadInt32LittleEndian(blob.AsSpan(4, 4))
            : BinaryPrimitives.ReadInt32BigEndian(blob.AsSpan(4, 4));

        if (srid != expectedSrid)
        {
            throw new InvalidDataException($"Expected SRS {expectedSrid} but found {srid}.");
        }

        var wkb = blob[(HeaderBytes + EnvelopeBytes[envelopeCode])..];
        return new WKBReader().Read(wkb);
    }
}
