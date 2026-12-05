using Housing.Domain.Errors;
using Housing.Domain.Events;
using Housing.Domain.States;
using Housing.Domain.ValueObjects;
using Housing.Functional;

namespace Housing.Domain.Operations;

/// <summary>Checks the resident's entitlement and arrival or transfer intent.</summary>
public static class StayAuthorization
{
    extension(DormStay.Unvalidated state)
    {
        /// <summary>Requires a current entitlement and the appropriate existing occupancy.</summary>
        public Result<DormStay.Authorized, WorkflowError> Authorize(HousingRight? right, DormStay.Occupied? current, DateTimeOffset now)
        {
            if (right is null || right.Id != state.Command.AllocationId)
            {
                return new Result<DormStay.Authorized, WorkflowError>.Error(new WorkflowError.Missing("allocation"));
            }

            DateOnly today = DateOnly.FromDateTime(now.UtcDateTime);
            return Rules.Check(
                (today >= right.Period.StartsOn && today < right.Period.EndsBefore, "allocationId",
                    "The housing entitlement is not current."),
                (state.Command.IsTransfer is not null, "isTransfer", "Specify arrival or transfer."),
                (state.Command.IsTransfer is null || state.Command.IsTransfer == (current is not null),
                    "isTransfer", "Arrivals require no existing stay; transfers require an existing stay."))
                .Map(_ => new DormStay.Authorized(state.Command, right, current));
        }
    }
}

/// <summary>Selects a compatible bed from available inventory.</summary>
public static class BedSelection
{
    extension(DormStay.Authorized state)
    {
        /// <summary>Restricts arrivals and transfers to the original pool and transfers to another room.</summary>
        public Result<DormStay.BedSelected, WorkflowError> Select(HousingInventory inventory, IReadOnlySet<BedId> unavailable)
        {
            var requested = BedId.Parse(state.Command.BedCode);
            var target = requested is Result<BedId, BedIdError>.Ok bed
                ? inventory.Beds.FirstOrDefault(option => option.Id == bed.Value
                    && option.Pool == state.Right.Pool && !unavailable.Contains(option.Id)
                    && option.Room != state.PreviousStay?.Bed.Room)
                : null;
            return target is not null
                ? new Result<DormStay.BedSelected, WorkflowError>.Ok(new(state, target))
                : new Result<DormStay.BedSelected, WorkflowError>.Error(new WorkflowError.Conflict("bedCode",
                    "Choose a vacant bed in the allocated pool and, for a transfer, in another room."));
        }
    }
}

/// <summary>Builds a placement proposal without touching stored occupancy.</summary>
public static class PlacementPreparation
{
    extension(DormStay.BedSelected state)
    {
        /// <summary>Fixes the selected bed and placement timestamp.</summary>
        public DormStay.PlacementPrepared Prepare(DateTimeOffset now) => new(state, now);
    }
}

/// <summary>Verifies the operator's handover and release receipts.</summary>
public static class HandoverVerification
{
    extension(DormStay.PlacementPrepared state)
    {
        /// <summary>Requires handover, and a distinct release receipt for transfers.</summary>
        public Result<DormStay.HandoverVerified, WorkflowError> Verify()
        {
            var request = state.Selection.Request;
            var handover = HandoverReceiptId.Create(request.Command.HandoverReceiptId);
            var release = HandoverReceiptId.Create(request.Command.ReleaseReceiptId);
            return Rules.Check(
                (handover is Result<HandoverReceiptId, HandoverReceiptIdError>.Ok,
                    "handoverReceiptId", "A handover receipt is required."),
                (request.PreviousStay is null ? request.Command.ReleaseReceiptId is null
                    : release is Result<HandoverReceiptId, HandoverReceiptIdError>.Ok
                        && request.Command.ReleaseReceiptId != request.Command.HandoverReceiptId,
                    "releaseReceiptId", "A distinct release receipt is required only for a transfer."))
                .Map(_ => new DormStay.HandoverVerified(state, Extract(handover),
                    request.PreviousStay is { } previous ? new(previous.Bed.Id, Extract(release)) : null));
        }
    }

    private static HandoverReceiptId Extract(Result<HandoverReceiptId, HandoverReceiptIdError> receipt) =>
        receipt.GetValueOrThrow(_ => new InvalidOperationException("Validated receipt was lost."));
}

/// <summary>Finishes the proposal and projects the local success event.</summary>
public static class StayPlacement
{
    extension(DormStay.HandoverVerified state)
    {
        /// <summary>Creates the next version of the resident's stay.</summary>
        public DormStay.Occupied Place() => new(state.Placement.Selection.Request.Right,
            state.Placement.Selection.Bed, state.Placement.PlacedAt, state.Handover, state.Transfer,
            (state.Placement.Selection.Request.PreviousStay?.Revision ?? 0) + 1);
    }

    extension(DormStay.Occupied state)
    {
        /// <summary>Records the assigned bed and any released bed.</summary>
        public ResidentPlacedEvent ToEvent() => new(state.Right.Id, state.Bed.Id, state.Transfer?.ReleasedBed, state.PlacedAt);
    }
}
