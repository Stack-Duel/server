using Azure.Messaging.ServiceBus;
using Moq;
using StackDuel.Application.Messaging;
using StackDuel.Infrastructure.Messaging;

namespace StackDuel.Infrastructure.Tests.Messaging;

public sealed class AzureServiceBusMessagePublisherTests
{
    private const string QueueName = "test-queue";

    private readonly Mock<ServiceBusClient> _client = new();
    private readonly Mock<ServiceBusSender> _sender = new();
    private readonly List<ServiceBusMessage> _sentMessages = [];

    public AzureServiceBusMessagePublisherTests()
    {
        _client.Setup(client => client.CreateSender(QueueName)).Returns(_sender.Object);
        _sender
            .Setup(sender => sender.SendMessageAsync(It.IsAny<ServiceBusMessage>(), It.IsAny<CancellationToken>()))
            .Callback<ServiceBusMessage, CancellationToken>((message, _) => _sentMessages.Add(message))
            .Returns(Task.CompletedTask);
    }

    private sealed record PlainMessage(string Value) : IMessage
    {
        public static string QueueName => AzureServiceBusMessagePublisherTests.QueueName;
    }

    private sealed record IdempotentMessage(string Value) : IMessage, IIdempotentMessage
    {
        public static string QueueName => AzureServiceBusMessagePublisherTests.QueueName;

        public string IdempotencyKey => Value;
    }

    private AzureServiceBusMessagePublisher CreatePublisher() => new(_client.Object);

    private void StubBatches(Func<ServiceBusMessage, bool> tryAdd)
    {
        _sender
            .Setup(sender => sender.CreateMessageBatchAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => ServiceBusModelFactory.ServiceBusMessageBatch(
                batchSizeBytes: 1024,
                batchMessageStore: [],
                batchOptions: new CreateMessageBatchOptions(),
                tryAddCallback: tryAdd
            ));
    }

    [Fact]
    public async Task PublishAsync_SendsOneJsonMessageOnTheTypesQueue()
    {
        await CreatePublisher().PublishAsync(new PlainMessage("hello"));

        ServiceBusMessage sent = Assert.Single(_sentMessages);
        Assert.Equal("application/json", sent.ContentType);
        Assert.Contains("hello", sent.Body.ToString(), StringComparison.Ordinal);
        _client.Verify(client => client.CreateSender(QueueName), Times.Once);
    }

    [Fact]
    public async Task PublishAsync_WhenTheMessageIsIdempotent_StampsTheIdempotencyKeyAsTheMessageId()
    {
        await CreatePublisher().PublishAsync(new IdempotentMessage("dedupe-key"));

        Assert.Equal("dedupe-key", Assert.Single(_sentMessages).MessageId);
    }

    [Fact]
    public async Task PublishBatchAsync_WhenThereAreNoMessages_NeverCreatesASender()
    {
        await CreatePublisher().PublishBatchAsync(Array.Empty<PlainMessage>());

        _client.Verify(client => client.CreateSender(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task PublishBatchAsync_WhenEveryMessageFits_SendsASingleBatch()
    {
        StubBatches(_ => true);

        await CreatePublisher().PublishBatchAsync<PlainMessage>([new("one"), new("two")]);

        _sender.Verify(
            sender => sender.SendMessagesAsync(It.IsAny<ServiceBusMessageBatch>(), It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task PublishBatchAsync_WhenTheBatchFillsUp_FlushesItAndStartsANewOne()
    {
        int accepted = 0;
        StubBatches(_ => accepted++ != 1);

        await CreatePublisher().PublishBatchAsync<PlainMessage>([new("one"), new("two"), new("three")]);

        _sender.Verify(
            sender => sender.SendMessagesAsync(It.IsAny<ServiceBusMessageBatch>(), It.IsAny<CancellationToken>()),
            Times.Exactly(2)
        );
        _sender.Verify(
            sender => sender.CreateMessageBatchAsync(It.IsAny<CancellationToken>()),
            Times.Exactly(2)
        );
    }

    [Fact]
    public async Task PublishBatchAsync_WhenASingleMessageCannotFitAnEmptyBatch_Fails()
    {
        StubBatches(_ => false);

        InvalidOperationException exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreatePublisher().PublishBatchAsync<PlainMessage>([new("too-large")])
        );

        Assert.Contains("exceeds the Azure Service Bus message size limit", exception.Message, StringComparison.Ordinal);
        _sender.Verify(
            sender => sender.SendMessagesAsync(It.IsAny<ServiceBusMessageBatch>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task PublishScheduledAsync_ReturnsTheSequenceNumberTheBrokerAssigned()
    {
        DateTimeOffset scheduledFor = DateTimeOffset.UtcNow.AddMinutes(5);
        _sender
            .Setup(sender =>
                sender.ScheduleMessageAsync(
                    It.IsAny<ServiceBusMessage>(),
                    scheduledFor,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(42L);

        long sequenceNumber = await CreatePublisher()
            .PublishScheduledAsync(new PlainMessage("later"), scheduledFor);

        Assert.Equal(42L, sequenceNumber);
    }

    [Fact]
    public async Task CancelScheduledAsync_CancelsBySequenceNumber()
    {
        await CreatePublisher().CancelScheduledAsync<PlainMessage>(42L);

        _sender.Verify(
            sender => sender.CancelScheduledMessageAsync(42L, It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task CancelScheduledAsync_WhenTheMessageIsAlreadyGone_IsTreatedAsSuccess()
    {
        _sender
            .Setup(sender => sender.CancelScheduledMessageAsync(It.IsAny<long>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ServiceBusException("already delivered", ServiceBusFailureReason.MessageNotFound));

        Exception? thrown = await Record.ExceptionAsync(
            () => CreatePublisher().CancelScheduledAsync<PlainMessage>(42L)
        );

        Assert.Null(thrown);
    }

    [Fact]
    public async Task CancelScheduledAsync_WhenTheBrokerFailsForAnotherReason_Surfaces()
    {
        _sender
            .Setup(sender => sender.CancelScheduledMessageAsync(It.IsAny<long>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ServiceBusException("throttled", ServiceBusFailureReason.ServiceBusy));

        await Assert.ThrowsAsync<ServiceBusException>(
            () => CreatePublisher().CancelScheduledAsync<PlainMessage>(42L)
        );
    }
}