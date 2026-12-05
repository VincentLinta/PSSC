using Housing.Events;
using Microsoft.Extensions.Options;

namespace Housing.EventProcessor;

internal sealed class SubscriptionWorker(IEventListener listener, IOptions<EventProcessorOptions> options) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await listener.StartAsync(new(options.Value.TopicName), new(options.Value.SubscriptionName), stoppingToken);
        await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await listener.StopAsync(cancellationToken);
        await base.StopAsync(cancellationToken);
    }
}
