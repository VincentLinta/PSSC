using System.ComponentModel.DataAnnotations;

namespace Housing.Events.ServiceBus;

/// <summary>CloudEvents identity of the publishing service.</summary>
public sealed class ServiceBusEventsOptions
{
    /// <summary>The configuration section.</summary>
    public const string SectionName = "ServiceBusEvents";

    /// <summary>The absolute URI identifying the producer.</summary>
    [Required]
    public Uri Source { get; set; } = new("urn:pssc:housing");
}
