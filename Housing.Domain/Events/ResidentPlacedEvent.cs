using Housing.Domain.ValueObjects;

namespace Housing.Domain.Events;

/// <summary>A successful arrival or transfer, visible only in the occupancy context.</summary>
public sealed record ResidentPlacedEvent(Guid AllocationId, BedId Bed, BedId? ReleasedBed, DateTimeOffset PlacedAt);
