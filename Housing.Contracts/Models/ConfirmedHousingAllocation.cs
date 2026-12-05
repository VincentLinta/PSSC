namespace Housing.Contracts.Models;

/// <summary>A student may occupy a compatible bed for this term.</summary>
public sealed record ConfirmedHousingAllocation(Guid Id, Guid StudentId, string PoolCode,
    DateOnly StartsOn, DateOnly EndsBefore);
