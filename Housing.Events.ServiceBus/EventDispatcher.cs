using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Housing.Events.ServiceBus;

internal interface IEventDispatcher
{
    string EventType { get; }
    Task<EventProcessingResult> DispatchAsync(object? data, CancellationToken ct);
}

internal sealed partial class EventDispatcher<TEvent>(IServiceScopeFactory scopeFactory, ILogger<EventDispatcher<TEvent>> logger)
    : IEventDispatcher where TEvent : IIntegrationEvent
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerOptions.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        AllowDuplicateProperties = false,
    };

    public string EventType => TEvent.EventType;

    public async Task<EventProcessingResult> DispatchAsync(object? data, CancellationToken ct)
    {
        TEvent? message;
        try
        {
            message = data is JsonElement json ? json.Deserialize<TEvent>(Options) : default;
        }
        catch (JsonException)
        {
            LogInvalidContract(logger, EventType);
            return EventProcessingResult.Failed;
        }

        if (message is null)
        {
            LogInvalidContract(logger, EventType);
            return EventProcessingResult.Failed;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IEventHandler<TEvent>>().HandleAsync(message, ct);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Invalid event data for contract {EventType}.")]
    private static partial void LogInvalidContract(ILogger logger, string eventType);
}
