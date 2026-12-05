namespace Housing.Data.Entities;

/// <summary>EF projection of an allocation entitling the student to a place.</summary>
internal sealed class HousingRightEntity
{
    public Guid Id { get; set; }
    public Guid RoundId { get; set; }
    public Guid StudentId { get; set; }
    public required string PoolCode { get; set; }
    public DateOnly StartsOn { get; set; }
    public DateOnly EndsBefore { get; set; }
}
