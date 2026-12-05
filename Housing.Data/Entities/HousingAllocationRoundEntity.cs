namespace Housing.Data.Entities;

/// <summary>EF storage for the frozen round and its offer decisions.</summary>
internal sealed class HousingAllocationRoundEntity
{
    public Guid Id { get; set; }
    public DateOnly StartsOn { get; set; }
    public DateOnly EndsBefore { get; set; }
    public required string Phase { get; set; }
    public required string LedgerJson { get; set; }
    public DateTimeOffset? FinalizedAt { get; set; }
    public byte[] Version { get; set; } = [];
}
