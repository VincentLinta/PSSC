namespace Housing.Events;

/// <summary>Identifies a published integration contract independently of its CLR type name.</summary>
public interface IIntegrationEvent
{
    /// <summary>The stable, versioned routing key.</summary>
    static abstract string EventType { get; }
}

/// <summary>A validated broker topic name.</summary>
public readonly record struct TopicName
{
    /// <summary>Requires a nonempty topic name.</summary>
    public TopicName(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value;
    }

    /// <summary>The configured broker name.</summary>
    public string Value { get; }
}

/// <summary>A validated consumer subscription name.</summary>
public readonly record struct SubscriptionName
{
    /// <summary>Requires a nonempty subscription name.</summary>
    public SubscriptionName(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value;
    }

    /// <summary>The configured broker name.</summary>
    public string Value { get; }
}

/// <summary>Publishes a versioned integration contract.</summary>
public interface IEventSender
{
    /// <summary>Sends the event to the configured topic.</summary>
    Task SendAsync<TEvent>(TopicName topic, TEvent @event, CancellationToken ct) where TEvent : IIntegrationEvent;
}

/// <summary>Starts and stops a consumer subscription.</summary>
public interface IEventListener : IAsyncDisposable
{
    /// <summary>Starts the given subscription idempotently.</summary>
    Task StartAsync(TopicName topic, SubscriptionName subscription, CancellationToken ct);

    /// <summary>Stops receiving events and waits for active handlers.</summary>
    Task StopAsync(CancellationToken ct);
}

/// <summary>Processes the contract in a consumer context.</summary>
public interface IEventHandler<in TEvent> where TEvent : IIntegrationEvent
{
    /// <summary>Returns the requested settlement without calling broker APIs.</summary>
    Task<EventProcessingResult> HandleAsync(TEvent @event, CancellationToken ct);
}

/// <summary>How the broker should settle a delivery.</summary>
public enum EventProcessingResult
{
    /// <summary>Complete the delivery.</summary>
    Completed,
    /// <summary>Abandon for redelivery.</summary>
    Retry,
    /// <summary>Dead-letter the delivery.</summary>
    Failed,
}
