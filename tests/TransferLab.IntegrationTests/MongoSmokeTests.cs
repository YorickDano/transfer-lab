using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;
using TransferLab.IntegrationTests.Infrastructure;
using Xunit;

namespace TransferLab.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
[Trait("Category", "Integration")]
public class MongoSmokeTests(IntegrationTestFixture fixture)
{
    private const string DatabaseName = "transfer_lab_smoke";
    private const string CollectionName = "smoke_documents";

    [Fact]
    public async Task Insert_and_read_document_succeeds_and_replica_set_supports_transactions()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));

        // Best practice: in real services MongoClient is thread-safe and registered as a Singleton.
        var client = new MongoClient(fixture.MongoConnectionString);
        var database = client.GetDatabase(DatabaseName);
        var collection = database.GetCollection<SmokeDocument>(CollectionName);

        var id = $"smoke-{Guid.NewGuid():N}";
        var expected = new SmokeDocument
        {
            Id = id,
            Message = "hello-mongo-replica-set",
            CreatedAtUtc = DateTime.UtcNow
        };

        // Also proves our single-node replica set is initialized properly:
        // transactions fail immediately on standalone MongoDB without oplog.
        using var session = await client.StartSessionAsync(cancellationToken: cts.Token);
        session.StartTransaction();

        await collection.InsertOneAsync(session, expected, cancellationToken: cts.Token);
        await session.CommitTransactionAsync(cts.Token);

        var actual = await collection
            .Find(x => x.Id == id)
            .FirstOrDefaultAsync(cts.Token);

        Assert.NotNull(actual);
        Assert.Equal(expected.Id, actual.Id);
        Assert.Equal(expected.Message, actual.Message);
    }

    [Fact]
    public async Task Find_returns_null_when_document_does_not_exist()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        var client = new MongoClient(fixture.MongoConnectionString);
        var collection = client
            .GetDatabase(DatabaseName)
            .GetCollection<SmokeDocument>(CollectionName);

        var missingId = $"missing-{Guid.NewGuid():N}";

        var result = await collection
            .Find(x => x.Id == missingId)
            .FirstOrDefaultAsync(cts.Token);

        Assert.Null(result);
    }

    private sealed class SmokeDocument
    {
        [BsonId]
        public required string Id { get; init; }

        public required string Message { get; init; }

        public required DateTime CreatedAtUtc { get; init; }
    }
}
