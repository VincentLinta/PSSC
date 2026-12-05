using System.Collections.Concurrent;
using System.Text.Json;
using Azure.Messaging.ServiceBus;
using CloudNative.CloudEvents;
using CloudNative.CloudEvents.SystemTextJson;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Housing.Events.ServiceBus;

internal sealed partial class ServiceBusTopicEventSender(ServiceBusClient client, TimeProvider clock,
    IOptions<ServiceBusEventsOptions> options, ILogger<ServiceBusTopicEventSender> logger) : IEventSender, IAsyncDisposable
{
    private readonly ConcurrentDictionary<TopicName, Lazy<ServiceBusSender>> senders = new();
    private readonly JsonEventFormatter formatter = new(JsonSerializerOptions.Web, default);

    public async Task SendAsync<TEvent>(TopicName topic, TEvent @event, CancellationToken ct) where TEvent : IIntegrationEvent
    {
        var envelope = new CloudEvent
        {
            Id = Guid.NewGuid().ToString("D"),
            Type = TEvent.EventType,
            Source = options.Value.Source,
            Time = clock.GetUtcNow(),
            DataContentType = "application/json",
            Data = @event,
        };
        var payload = formatter.EncodeStructuredModeMessage(envelope, out var contentType);
        var message = new ServiceBusMessage(new BinaryData(payload))
        {
            MessageId = envelope.Id,
            Subject = TEvent.EventType,
            ContentType = contentType.ToString(),
        };
        var sender = senders.GetOrAdd(topic, key => new Lazy<ServiceBusSender>(() => client.CreateSender(key.Value))).Value;
        await sender.SendMessageAsync(message, ct);
        LogPublished(logger, TEvent.EventType, topic.Value);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var sender in senders.Values)
        {
            if (sender.IsValueCreated)
            {
                await sender.Value.DisposeAsync();
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Published {EventType} to {Topic}.")]
    private static partial void LogPublished(ILogger logger, string eventType, string topic);
}
