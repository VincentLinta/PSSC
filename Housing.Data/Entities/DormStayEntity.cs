namespace Housing.Data.Entities;

/// <summary>EF storage for the resident's current bed and the latest handover.</summary>
internal sealed class DormStayEntity
{
    public Guid AllocationId { get; set; }
    public HousingRightEntity Right { get; set; } = null!;
    public required string BedCode { get; set; }
    public required string Room { get; set; }
    public DateOnly StartsOn { get; set; }
    public DateOnly EndsBefore { get; set; }
    public DateTimeOffset PlacedAt { get; set; }
    public Guid HandoverReceiptId { get; set; }
    public string? ReleasedBedCode { get; set; }
    public Guid? ReleaseReceiptId { get; set; }
    public int Revision { get; set; }
}
