namespace Housing.Api.Models;

/// <summary>Authorizes an arrival or transfer and attests to physical handover.</summary>
public sealed record PlaceResidentRequest(bool? IsTransfer = null, string? BedCode = null, Guid? HandoverReceiptId = null,
    Guid? ReleaseReceiptId = null);

/// <summary>A housing right and the bed currently assigned to it, if any.</summary>
public sealed record HousingPlacementResponse(Guid AllocationId, Guid RoundId, Guid StudentId, string PoolCode,
    DateOnly StartsOn, DateOnly EndsBefore, string? BedCode, DateTimeOffset? PlacedAt);

/// <summary>The result of a successful arrival or transfer.</summary>
public sealed record ResidentPlacedResponse(Guid AllocationId, string BedCode, string? ReleasedBedCode, DateTimeOffset PlacedAt);
