using Lantern.Importer;

namespace Lantern.IntegrationTests.Importer;

public sealed class BritishNationalGridTests
{
    [Fact]
    public void The_grid_origin_is_close_to_49_north_2_west()
    {
        var (latitude, longitude) = BritishNationalGrid.ToWgs84(400_000, -100_000);

        Assert.InRange(latitude, 48.995, 49.005);
        Assert.InRange(longitude, -2.005, -1.995);
    }

    [Fact]
    public void Windermere_comes_out_where_it_should()
    {
        // Grid reference SD 413 986.
        var (latitude, longitude) = BritishNationalGrid.ToWgs84(341_300, 498_600);

        Assert.InRange(latitude, 54.36, 54.40);
        Assert.InRange(longitude, -2.93, -2.89);
    }
}
