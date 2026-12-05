using System.Diagnostics;
using Housing.Domain.Commands;
using Housing.Domain.ValueObjects;

namespace Housing.Domain.States;

/// <summary>The proposed transition from a housing right to a persisted bed assignment.</summary>
public abstract record DormStay
{
    private DormStay() { }

    /// <summary>Raw input from the operator.</summary>
    public sealed record Unvalidated(PlaceResidentCommand Command) : DormStay;

    /// <summary>An existing right permits an arrival or a transfer.</summary>
    public sealed record Authorized(PlaceResidentCommand Command, HousingRight Right, Occupied? PreviousStay) : DormStay;

    /// <summary>A compatible, vacant target bed has been selected.</summary>
    public sealed record BedSelected(Authorized Request, DormitoryBed Bed) : DormStay;

    /// <summary>The new placement and any old-bed release have been prepared.</summary>
    public sealed record PlacementPrepared(BedSelected Selection, DateTimeOffset PlacedAt) : DormStay;

    /// <summary>The physical handover has been attested.</summary>
    public sealed record HandoverVerified(PlacementPrepared Placement, HandoverReceiptId Handover,
        TransferReceipt? Transfer) : DormStay;

    /// <summary>A resident occupies the assigned bed for the entitlement's period.</summary>
    public sealed record Occupied(HousingRight Right, DormitoryBed Bed, DateTimeOffset PlacedAt,
        HandoverReceiptId Handover, TransferReceipt? Transfer, int Revision) : DormStay;

    /// <summary>Folds all proposed and completed placement states.</summary>
    public TResult Match<TResult>(Func<Unvalidated, TResult> unvalidated, Func<Authorized, TResult> authorized,
        Func<BedSelected, TResult> bedSelected, Func<PlacementPrepared, TResult> prepared,
        Func<HandoverVerified, TResult> verified, Func<Occupied, TResult> occupied) => this switch
    {
        Unvalidated state => unvalidated(state),
        Authorized state => authorized(state),
        BedSelected state => bedSelected(state),
        PlacementPrepared state => prepared(state),
        HandoverVerified state => verified(state),
        Occupied state => occupied(state),
        _ => throw new UnreachableException(),
    };
}

/// <summary>One finalized allocation entitles a student to a place from a given pool.</summary>
public sealed record HousingRight(Guid Id, Guid RoundId, StudentId Student, DormitoryPoolId Pool, HousingPeriod Period);

/// <summary>One bed in a named room and pool.</summary>
public sealed record DormitoryBed(BedId Id, string Room, DormitoryPoolId Pool);

/// <summary>Inventory configured for this installation.</summary>
public sealed record HousingInventory(IReadOnlyList<DormitoryBed> Beds);

/// <summary>The existing bed released during a transfer and its receipt.</summary>
public sealed record TransferReceipt(BedId ReleasedBed, HandoverReceiptId Release);
