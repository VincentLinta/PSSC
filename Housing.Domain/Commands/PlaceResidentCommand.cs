namespace Housing.Domain.Commands;

/// <summary>Records an arrival or transfer authorized by the housing operator.</summary>
public sealed record PlaceResidentCommand(Guid AllocationId, bool? IsTransfer, string? BedCode,
    Guid? HandoverReceiptId, Guid? ReleaseReceiptId);
