using Moq;
using RabbitMQ.Client;
using StackDuel.Application.Messaging;
using StackDuel.Infrastructure.Messaging;
using System.Text;
using System.Text.Json;

namespace StackDuel.Infrastructure.Tests.Messaging;

public sealed class RabbitMqMessagePublisherTests
{
    private const string QueueName = "test-queue";

    private readonly Mock<IConnection> _connection = new();
    private readonly Mock<IModel> _channel = new(MockBehavior.Loose);
    private readonly Mock<IBasicProperties> _properties = new();

    public RabbitMqMessagePublisherTests()
    {
        _connection.Setup(connection => connection.CreateModel()).Returns(_channel.Object);
        _channel.Setup(channel => channel.CreateBasicProperties()).Returns(_properties.Object);
    }

    private sealed record PlainMessage(string Value) : IMessage
    {
        public static string QueueName => RabbitMqMessagePublisherTests.QueueName;
    }

    private sealed record IdempotentMessage(string Value) : IMessage, IIdempotentMessage
    {
        public static string QueueName => RabbitMqMessagePublisherTests.QueueName;

        public string IdempotencyKey => Value;
    }

    private RabbitMqMessagePublisher CreatePublisher() => new(_connection.Object);

    private static bool BodyMatches<T>(ReadOnlyMemory<byte> body, T expected) =>
        Encoding.UTF8.GetString(body.Span).Equals(JsonSerializer.Serialize(expected), StringComparison.Ordinal);

    [Fact]
    public async Task PublishAsync_DeclaresTheQueueAndPublishesAPersistentMessage()
    {
        PlainMessage message = new("hello");

        await CreatePublisher().PublishAsync(message);

        _channel.Verify(
            channel => channel.QueueDeclare(QueueName, true, false, false, null),
            Times.Once
        );
        _properties.VerifySet(properties => properties.Persistent = true, Times.Once);
        _channel.Verify(
            channel =>
                channel.BasicPublish(
                    "",
                    QueueName,
                    false,
                    _properties.Object,
                    It.Is<ReadOnlyMemory<byte>>(body => BodyMatches(body, message))
                ),
            Times.Once
        );
        _channel.Verify(channel => channel.Dispose(), Times.Once);
    }

    [Fact]
    public async Task PublishAsync_WhenTheMessageIsIdempotent_StampsTheIdempotencyKeyAsTheMessageId()
    {
        await CreatePublisher().PublishAsync(new IdempotentMessage("dedupe-key"));

        _properties.VerifySet(properties => properties.MessageId = "dedupe-key", Times.Once);
    }

    [Fact]
    public async Task PublishAsync_WhenTheMessageIsNotIdempotent_LeavesTheMessageIdUnset()
    {
        await CreatePublisher().PublishAsync(new PlainMessage("hello"));

        _properties.VerifySet(properties => properties.MessageId = It.IsAny<string>(), Times.Never);
    }

    [Fact]
    public async Task PublishBatchAsync_WhenThereAreNoMessages_NeverOpensAChannel()
    {
        await CreatePublisher().PublishBatchAsync(Array.Empty<PlainMessage>());

        _connection.Verify(connection => connection.CreateModel(), Times.Never);
    }

    [Fact]
    public async Task PublishBatchAsync_PublishesEveryMessageOnOneConfirmedChannel()
    {
        PlainMessage[] messages = [new("one"), new("two"), new("three")];

        await CreatePublisher().PublishBatchAsync(messages);

        _connection.Verify(connection => connection.CreateModel(), Times.Once);
        _channel.Verify(channel => channel.ConfirmSelect(), Times.Once);
        _channel.Verify(
            channel =>
                channel.BasicPublish(
                    "",
                    QueueName,
                    false,
                    _properties.Object,
                    It.IsAny<ReadOnlyMemory<byte>>()
                ),
            Times.Exactly(messages.Length)
        );
        _channel.Verify(channel => channel.WaitForConfirmsOrDie(), Times.Once);
    }

    [Fact]
    public async Task PublishBatchAsync_WhenCancelledPartWayThrough_StopsPublishing()
    {
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();
        PlainMessage[] messages = [new("one"), new("two")];

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => CreatePublisher().PublishBatchAsync(messages, cancellation.Token)
        );

        _channel.Verify(
            channel =>
                channel.BasicPublish(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<bool>(),
                    It.IsAny<IBasicProperties>(),
                    It.IsAny<ReadOnlyMemory<byte>>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task PublishScheduledAsync_BindsADelayedExchangeAndCarriesTheDelayHeader()
    {
        DateTimeOffset scheduledFor = DateTimeOffset.UtcNow.AddMinutes(5);

        long handle = await CreatePublisher().PublishScheduledAsync(new PlainMessage("later"), scheduledFor);

        Assert.Equal(0L, handle);
        _channel.Verify(
            channel =>
                channel.ExchangeDeclare(
                    $"{QueueName}.delayed",
                    "x-delayed-message",
                    true,
                    false,
                    It.Is<IDictionary<string, object>>(arguments =>
                        (string)arguments["x-delayed-type"] == "direct"
                    )
                ),
            Times.Once
        );
        _channel.Verify(
            channel => channel.QueueBind(QueueName, $"{QueueName}.delayed", QueueName, null),
            Times.Once
        );
        _properties.VerifySet(
            properties =>
                properties.Headers = It.Is<IDictionary<string, object>>(headers => (long)headers["x-delay"] > 0),
            Times.Once
        );
    }

    [Fact]
    public async Task PublishScheduledAsync_WhenTheScheduleIsAlreadyPast_ClampsTheDelayToZero()
    {
        await CreatePublisher()
            .PublishScheduledAsync(new PlainMessage("overdue"), DateTimeOffset.UtcNow.AddMinutes(-5));

        _properties.VerifySet(
            properties =>
                properties.Headers = It.Is<IDictionary<string, object>>(headers => (long)headers["x-delay"] == 0L),
            Times.Once
        );
    }

    [Fact]
    public void CancelScheduledAsync_IsNotSupportedBecauseThePluginHasNoCancelByHandleApi() =>
        Assert.Throws<NotSupportedException>(() =>
        {
            _ = CreatePublisher().CancelScheduledAsync<PlainMessage>(sequenceNumber: 0);
        });
}