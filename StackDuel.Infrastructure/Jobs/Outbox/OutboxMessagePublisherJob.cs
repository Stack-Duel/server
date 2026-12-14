using Microsoft.Extensions.Logging;
using Quartz;

namespace StackDuel.Infrastructure.Jobs.Outbox;

[DisallowConcurrentExecution]
internal sealed partial class OutboxMessagePublisherJob(
    OutboxMessagePublisherService publisherService,
    ILogger<OutboxMessagePublisherJob> logger
) : IJob
{
    public static readonly JobKey Key = new(nameof(OutboxMessagePublisherJob), "Outbox");

    public async Task Execute(IJobExecutionContext context)
    {
        LogExecuting();
        await publisherService.PublishAvailableAsync(context.CancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Executing outbox message publisher job")]
    private partial void LogExecuting();
}
