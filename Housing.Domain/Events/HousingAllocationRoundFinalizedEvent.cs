using Housing.Domain.States;

namespace Housing.Domain.Events;

/// <summary>The final result and the unfilled capacity of the round.</summary>
public sealed record HousingAllocationRoundFinalizedEvent(Guid RoundId, IReadOnlyList<HousingRight> Allocations,
    IReadOnlyDictionary<string, int> UnfilledByPool);
