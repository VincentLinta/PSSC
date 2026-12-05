using System.Diagnostics;
using Housing.Domain.Commands;
using Housing.Domain.ValueObjects;

namespace Housing.Domain.States;

/// <summary>The lifecycle of one immutable ranking and its pool quotas.</summary>
public abstract record HousingAllocationRound
{
    private HousingAllocationRound() { }

    /// <summary>Raw configuration before it has been checked against the inventory.</summary>
    public sealed record Unvalidated(StartHousingAllocationRoundCommand Command) : HousingAllocationRound;

    /// <summary>Validated parameters and the candidate snapshot.</summary>
    public sealed record Validated(AllocationPlan Plan, IReadOnlyList<QualifiedCandidate> Candidates) : HousingAllocationRound;

    /// <summary>The fixed candidate order for all offers in the round.</summary>
    public sealed record Ranked(AllocationPlan Plan, IReadOnlyList<QualifiedCandidate> Candidates) : HousingAllocationRound;

    /// <summary>The offer decision cycle.</summary>
    public sealed record OffersOpen(AllocationLedger Ledger) : HousingAllocationRound;

    /// <summary>No offers remain open or can be made.</summary>
    public sealed record DecisionsClosed(AllocationLedger Ledger) : HousingAllocationRound;

    /// <summary>The allocation results have been approved for publication.</summary>
    public sealed record Finalized(AllocationLedger Ledger, DateTimeOffset FinalizedAt) : HousingAllocationRound;

    /// <summary>Folds all lifecycle states.</summary>
    public TResult Match<TResult>(
        Func<Unvalidated, TResult> unvalidated, Func<Validated, TResult> validated, Func<Ranked, TResult> ranked,
        Func<OffersOpen, TResult> offersOpen, Func<DecisionsClosed, TResult> decisionsClosed,
        Func<Finalized, TResult> finalized) => this switch
    {
        Unvalidated state => unvalidated(state),
        Validated state => validated(state),
        Ranked state => ranked(state),
        OffersOpen state => offersOpen(state),
        DecisionsClosed state => decisionsClosed(state),
        Finalized state => finalized(state),
        _ => throw new UnreachableException(),
    };
}

/// <summary>A candidate admitted by the application context.</summary>
public sealed record QualifiedCandidate(Guid ApplicationId, Guid RoundId, StudentId Student,
    HousingScore Score, DateTimeOffset SubmittedAt, DormitoryPreferences Preferences);

/// <summary>The validated number of places in one pool.</summary>
public sealed record PoolQuota(DormitoryPoolId Pool, PoolCapacity Capacity);

/// <summary>Immutable configuration for an allocation round. Fees are in RON.</summary>
public sealed record AllocationPlan(Guid RoundId, HousingPeriod Period, DateTimeOffset OffersCloseAt,
    TimeSpan OfferLifetime, decimal RequiredFee, IReadOnlyList<PoolQuota> Quotas);

/// <summary>The round's snapshot of ranked candidates and every offer made to date.</summary>
public sealed record AllocationLedger(AllocationPlan Plan, IReadOnlyList<QualifiedCandidate> Candidates,
    IReadOnlyList<HousingOffer> Offers);

/// <summary>Identifying information common to all offer outcomes.</summary>
public sealed record OfferDetails(Guid Id, StudentId Student, DormitoryPoolId Pool, OfferWindow Window);

/// <summary>An offer in precisely one decision state.</summary>
public abstract record HousingOffer
{
    private HousingOffer(OfferDetails details) => Details = details;

    /// <summary>Identifies the offer and the place it reserves.</summary>
    public OfferDetails Details { get; }

    /// <summary>A place reserved pending a student decision.</summary>
    public sealed record Open(OfferDetails Offer) : HousingOffer(Offer);

    /// <summary>A place confirmed with a verified payment.</summary>
    public sealed record Accepted(OfferDetails Offer, Guid PaymentId) : HousingOffer(Offer);

    /// <summary>The student declined and the place was released.</summary>
    public sealed record Declined(OfferDetails Offer) : HousingOffer(Offer);

    /// <summary>The offer expired and the place was released.</summary>
    public sealed record Expired(OfferDetails Offer) : HousingOffer(Offer);
}

/// <summary>A payment attestation recorded by the trusted local payment adapter.</summary>
public sealed record PaymentConfirmation(Guid Id, Guid RoundId, Guid OfferId, Guid StudentId,
    decimal Amount, DateTimeOffset ConfirmedAt);

/// <summary>A decision on an existing offer.</summary>
public abstract record OfferDecision
{
    private OfferDecision() { }

    /// <summary>The student accepts using the receipt looked up at the boundary.</summary>
    public sealed record Accept(Guid StudentId, PaymentConfirmation? Payment) : OfferDecision;

    /// <summary>The student declines their offer.</summary>
    public sealed record Decline(Guid StudentId) : OfferDecision;

    /// <summary>The operator expires an offer when its window has elapsed.</summary>
    public sealed record Expire : OfferDecision;
}
