using System.Text.Json.Serialization;
using Lantern.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Lantern.IntegrationTests.Api;

[Collection(PostgresCollection.Name)]
public class JsonConfigurationTests
{
    private readonly PostgresFixture _fixture;

    public JsonConfigurationTests(PostgresFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Numbers_are_read_strictly_in_JSON()
    {
        await using var factory = new LanternApiFactory(_fixture.ConnectionString);

        var options = factory.Services
            .GetRequiredService<IOptions<JsonOptions>>()
            .Value;

        Assert.Equal(
            JsonNumberHandling.Strict,
            options.SerializerOptions.NumberHandling);
    }
}
