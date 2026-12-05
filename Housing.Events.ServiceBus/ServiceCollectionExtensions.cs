using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Housing.Events.ServiceBus;

/// <summary>Registration for the Azure Service Bus adapter.</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>Registers a singleton typed CloudEvents publisher.</summary>
    public static IServiceCollection AddServiceBusEventSender(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<ServiceBusEventsOptions>()
            .Bind(configuration.GetSection(ServiceBusEventsOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(options => options.Source is { IsAbsoluteUri: true }, "CloudEvents Source must be absolute.")
            .ValidateOnStart();
        services.TryAddSingleton<IEventSender, ServiceBusTopicEventSender>();
        return services;
    }

    /// <summary>Registers the listener and returns a builder for typed consumer handlers.</summary>
    public static ServiceBusEventListenerBuilder AddServiceBusEventListener(this IServiceCollection services)
    {
        services.TryAddSingleton<IEventListener, ServiceBusTopicEventListener>();
        return new(services);
    }
}

/// <summary>Adds dispatchers without exposing Azure types to handlers.</summary>
public sealed class ServiceBusEventListenerBuilder
{
    private readonly IServiceCollection services;

    internal ServiceBusEventListenerBuilder(IServiceCollection services) => this.services = services;

    /// <summary>Adds the handler and the dispatcher that resolves it in one scope per message.</summary>
    public ServiceBusEventListenerBuilder AddHandler<TEvent, THandler>()
        where TEvent : IIntegrationEvent where THandler : class, IEventHandler<TEvent>
    {
        services.AddScoped<IEventHandler<TEvent>, THandler>();
        services.AddSingleton<IEventDispatcher, EventDispatcher<TEvent>>();
        return this;
    }
}
