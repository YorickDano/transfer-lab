using Confluent.Kafka;
using Confluent.Kafka.Admin;
using TransferLab.IntegrationTests.Infrastructure;
using Xunit;

namespace TransferLab.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
[Trait("Category", "Integration")]
public class KafkaSmokeTests(IntegrationTestFixture fixture)
{
    [Fact]
    public async Task Producer_sends_message_and_consumer_reads_and_commits_it()
    {
        var topic = $"smoke.transfers.{Guid.NewGuid():N}";
        var groupId = $"smoke-group-{Guid.NewGuid():N}";
        var transferId = $"tr-{Guid.NewGuid():N}";
        var payload = "hello-transfer-lab";

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));

        // Best practice: Acks.All waits for all in-sync replicas; EnableIdempotence prevents
        // duplicate messages on transient producer retries.
        var producerConfig = new ProducerConfig
        {
            BootstrapServers = fixture.KafkaBootstrapServers,
            Acks = Acks.All,
            EnableIdempotence = true
        };

        using (var producer = new ProducerBuilder<string, string>(producerConfig).Build())
        {
            var deliveryResult = await producer.ProduceAsync(
                topic,
                new Message<string, string> { Key = transferId, Value = payload },
                cts.Token);

            Assert.Equal(PersistenceStatus.Persisted, deliveryResult.Status);
        }

        // Best practice: AutoOffsetReset.Earliest reads from the start if this consumer group
        // has no committed offset yet; EnableAutoCommit = false enforces explicit at-least-once
        // commits only AFTER processing succeeds.
        var consumerConfig = new ConsumerConfig
        {
            BootstrapServers = fixture.KafkaBootstrapServers,
            GroupId = groupId,
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false
        };

        using var consumer = new ConsumerBuilder<string, string>(consumerConfig).Build();
        consumer.Subscribe(topic);

        try
        {
            var consumeResult = consumer.Consume(cts.Token);

            Assert.NotNull(consumeResult);
            Assert.Equal(transferId, consumeResult.Message.Key);
            Assert.Equal(payload, consumeResult.Message.Value);

            // Commit offset explicitly only after verifying/processing the message.
            consumer.Commit(consumeResult);
        }
        finally
        {
            // Explicitly leave the consumer group so Kafka triggers an immediate rebalance
            // instead of waiting for session.timeout.ms to expire.
            consumer.Close();
        }
    }

    [Fact]
    public async Task Consumer_throws_operation_canceled_when_no_messages_arrive_before_timeout()
    {
        var emptyTopic = $"smoke.empty.{Guid.NewGuid():N}";
        var groupId = $"smoke-empty-group-{Guid.NewGuid():N}";

        // Best practice: create topics explicitly via AdminClient (or IaC in production)
        // instead of relying on broker auto-creation. A consumer subscribing to a non-existent
        // topic fails with ConsumeException (Unknown topic or partition).
        using (var adminClient = new AdminClientBuilder(new AdminClientConfig { BootstrapServers = fixture.KafkaBootstrapServers }).Build())
        {
            await adminClient.CreateTopicsAsync(
            [
                new TopicSpecification
                {
                    Name = emptyTopic,
                    NumPartitions = 1,
                    ReplicationFactor = 1
                }
            ]);
        }

        var consumerConfig = new ConsumerConfig
        {
            BootstrapServers = fixture.KafkaBootstrapServers,
            GroupId = groupId,
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false
        };

        using var consumer = new ConsumerBuilder<string, string>(consumerConfig).Build();
        consumer.Subscribe(emptyTopic);

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));

        try
        {
            Assert.Throws<OperationCanceledException>(() => consumer.Consume(cts.Token));
        }
        finally
        {
            consumer.Close();
        }
    }
}
