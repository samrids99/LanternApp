namespace Lantern.Importer;

public sealed class DriftException(WriteResult result, string message) : Exception(message)
{
    public WriteResult Result { get; } = result;
}
