using Testcontainers.Kafka;
using Testcontainers.MongoDb;
using Xunit;

namespace TransferLab.IntegrationTests.Infrastructure;

/// <summary>
/// Shared Testcontainers fixture for integration tests.
/// Starts isolated Kafka and MongoDB (replica set) containers once per test collection
/// and tears them down automatically after all tests finish.
/// </summary>
public sealed class IntegrationTestFixture : IAsyncLifetime
{
    private readonly KafkaContainer _kafkaContainer = new KafkaBuilder("confluentinc/cp-kafka:7.8.0")
        .Build();

    private readonly MongoDbContainer _mongoContainer = new MongoDbBuilder("mongo:8.0")
        .WithReplicaSet("rs0")
        .Build();

    public string KafkaBootstrapServers => _kafkaContainer.GetBootstrapAddress();

    public string MongoConnectionString => _mongoContainer.GetConnectionString();

    public async Task InitializeAsync()
    {
        // Best practice: start independent containers in parallel to minimize test startup time.
        await Task.WhenAll(
            _kafkaContainer.StartAsync(),
            _mongoContainer.StartAsync());
    }

    public async Task DisposeAsync()
    {
        await Task.WhenAll(
            _kafkaContainer.DisposeAsync().AsTask(),
            _mongoContainer.DisposeAsync().AsTask());
    }
}

[CollectionDefinition(Name)]
public sealed class IntegrationTestCollection : ICollectionFixture<IntegrationTestFixture>
{
    public const string Name = "Integration";
}
