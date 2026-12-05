using System.Collections.Frozen;
using System.Net.Mime;
using System.Text.Json;
using Azure.Messaging.ServiceBus;
using CloudNative.CloudEvents;
using CloudNative.CloudEvents.SystemTextJson;
using Microsoft.Extensions.Logging;

namespace Housing.Events.ServiceBus;

internal sealed partial class ServiceBusTopicEventListener(ServiceBusClient client,
    IEnumerable<IEventDispatcher> dispatchers, ILogger<ServiceBusTopicEventListener> logger) : IEventListener
{
    private readonly FrozenDictionary<string, IEventDispatcher> byEventType =
        dispatchers.ToFrozenDictionary(dispatcher => dispatcher.EventType, StringComparer.Ordinal);
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly JsonEventFormatter formatter = new(JsonSerializerOptions.Web, new() { AllowDuplicateProperties = false });
    private ServiceBusProcessor? processor;
    private (TopicName Topic, SubscriptionName Subscription) binding;

    public async Task StartAsync(TopicName topic, SubscriptionName subscription, CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try
        {
            if (processor is null)
            {
                processor = client.CreateProcessor(topic.Value, subscription.Value,
                    new ServiceBusProcessorOptions { AutoCompleteMessages = false, MaxConcurrentCalls = 2 });
                processor.ProcessMessageAsync += ProcessMessageAsync;
                processor.ProcessErrorAsync += ProcessErrorAsync;
                binding = (topic, subscription);
            }
            else if (binding != (topic, subscription))
            {
                throw new InvalidOperationException("The listener can only run its configured subscription.");
            }

            if (!processor.IsProcessing)
            {
                await processor.StartProcessingAsync(ct);
                LogStarted(logger, topic.Value, subscription.Value);
            }
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task StopAsync(CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try
        {
            if (processor is { IsProcessing: true })
            {
                await processor.StopProcessingAsync(ct);
            }
        }
        finally
        {
            gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (processor is not null)
        {
            await processor.DisposeAsync();
        }

        gate.Dispose();
    }

    private async Task ProcessMessageAsync(ProcessMessageEventArgs args)
    {
        var message = args.Message;
        var ct = args.CancellationToken;
        CloudEvent envelope;
        try
        {
            var contentType = new ContentType(message.ContentType);
            if (contentType.MediaType != "application/cloudevents+json")
            {
                throw new FormatException("Expected a structured JSON CloudEvent.");
            }

            envelope = formatter.DecodeStructuredModeMessage(message.Body.ToMemory(), contentType, extensionAttributes: null);
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException or JsonException)
        {
            LogDeadLetter(logger, message.MessageId, "InvalidCloudEvent");
            await args.DeadLetterMessageAsync(message, "InvalidCloudEvent", cancellationToken: ct);
            return;
        }

        if (envelope.Type is not { } eventType || !byEventType.TryGetValue(eventType, out var dispatcher))
        {
            LogDeadLetter(logger, message.MessageId, "NoHandler");
            await args.DeadLetterMessageAsync(message, "NoHandler", cancellationToken: ct);
            return;
        }

        switch (await dispatcher.DispatchAsync(envelope.Data, ct))
        {
            case EventProcessingResult.Completed:
                await args.CompleteMessageAsync(message, ct);
                break;
            case EventProcessingResult.Retry:
                await args.AbandonMessageAsync(message, cancellationToken: ct);
                break;
            case EventProcessingResult.Failed:
                LogDeadLetter(logger, message.MessageId, "HandlerFailed");
                await args.DeadLetterMessageAsync(message, "HandlerFailed", cancellationToken: ct);
                break;
            default:
                throw new System.Diagnostics.UnreachableException();
        }
    }

    private Task ProcessErrorAsync(ProcessErrorEventArgs args)
    {
        LogBrokerError(logger, args.Exception, args.EntityPath, args.ErrorSource);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Listening to {Topic}/{Subscription}.")]
    private static partial void LogStarted(ILogger logger, string topic, string subscription);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Dead-lettering message {MessageId}: {Reason}.")]
    private static partial void LogDeadLetter(ILogger logger, string messageId, string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "Service Bus processing failed for {EntityPath} at {ErrorSource}.")]
    private static partial void LogBrokerError(ILogger logger, Exception exception, string entityPath, ServiceBusErrorSource errorSource);
}
