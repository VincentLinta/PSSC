using Housing.Contracts.Models;
using Housing.Events;

namespace Housing.Contracts.Events;

/// <summary>The confirmed rights of one frozen allocation round.</summary>
public sealed record HousingAllocationsPublishedEvent(Guid RoundId,
    IReadOnlyList<ConfirmedHousingAllocation> Allocations) : IIntegrationEvent
{
    /// <inheritdoc />
    public static string EventType => "pssc.housing-allocations.published.v1";
}
