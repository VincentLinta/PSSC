using System.Collections.Immutable;
using Housing.Data.Entities;
using Housing.Domain.States;
using Housing.Domain.ValueObjects;

namespace Housing.Data.Repositories;

internal static class RoundStorage
{
    internal static HousingAllocationRound Read(HousingAllocationRoundEntity row)
    {
        var payload = Storage.Read<RoundPayload>(row.LedgerJson);
        var plan = new AllocationPlan(row.Id, Storage.Value(HousingPeriod.Create(row.StartsOn, row.EndsBefore)),
            payload.OffersCloseAt, payload.OfferLifetime, payload.RequiredFee,
            payload.Quotas.Select(quota => new PoolQuota(Storage.Value(DormitoryPoolId.Parse(quota.Pool)),
                Storage.Value(PoolCapacity.Create(quota.Capacity)))).ToImmutableArray());
        var candidates = payload.Candidates.Select(candidate => new QualifiedCandidate(candidate.Id, row.Id,
            Storage.Value(StudentId.Create(candidate.Student)), Storage.Value(HousingScore.Create(candidate.Score)),
            candidate.SubmittedAt, Storage.Value(DormitoryPreferences.Create(candidate.Preferences)))).ToImmutableArray();
        var ledger = new AllocationLedger(plan, candidates, payload.Offers.Select(ReadOffer).ToImmutableArray());
        return row.Phase switch
        {
            nameof(HousingAllocationRound.OffersOpen) => new HousingAllocationRound.OffersOpen(ledger),
            nameof(HousingAllocationRound.DecisionsClosed) => new HousingAllocationRound.DecisionsClosed(ledger),
            nameof(HousingAllocationRound.Finalized) when row.FinalizedAt is { } time =>
                new HousingAllocationRound.Finalized(ledger, time),
            _ => throw Storage.Invalid(nameof(HousingAllocationRoundEntity.Phase)),
        };
    }

    internal static AllocationLedger Ledger(HousingAllocationRound state) => state switch
    {
        HousingAllocationRound.OffersOpen open => open.Ledger,
        HousingAllocationRound.DecisionsClosed closed => closed.Ledger,
        HousingAllocationRound.Finalized finalized => finalized.Ledger,
        _ => throw new InvalidOperationException("Only the offer cycle and its final results can be persisted."),
    };

    internal static void Write(HousingAllocationRoundEntity row, HousingAllocationRound state)
    {
        AllocationLedger ledger = Ledger(state);
        var payload = new RoundPayload(ledger.Plan.OffersCloseAt, ledger.Plan.OfferLifetime, ledger.Plan.RequiredFee,
            ledger.Plan.Quotas.Select(quota => new QuotaPayload(quota.Pool.Value, quota.Capacity.Value)).ToArray(),
            ledger.Candidates.Select(candidate => new CandidatePayload(candidate.ApplicationId, candidate.Student.Value,
                candidate.Score.Value, candidate.SubmittedAt,
                candidate.Preferences.Pools.Select(pool => pool.Value).ToArray())).ToArray(),
            ledger.Offers.Select(offer => new OfferPayload(offer.Details.Id, offer.Details.Student.Value,
                offer.Details.Pool.Value, offer.Details.Window.OpensAt, offer.Details.Window.ExpiresAt,
                OfferPhase(offer), (offer as HousingOffer.Accepted)?.PaymentId)).ToArray());
        row.StartsOn = ledger.Plan.Period.StartsOn;
        row.EndsBefore = ledger.Plan.Period.EndsBefore;
        row.Phase = state.GetType().Name;
        row.FinalizedAt = (state as HousingAllocationRound.Finalized)?.FinalizedAt;
        row.LedgerJson = Storage.Write(payload);
    }

    internal static string OfferPhase(HousingOffer offer) => offer switch
    {
        HousingOffer.Open => nameof(HousingOffer.Open),
        HousingOffer.Accepted => nameof(HousingOffer.Accepted),
        HousingOffer.Declined => nameof(HousingOffer.Declined),
        HousingOffer.Expired => nameof(HousingOffer.Expired),
        _ => throw new System.Diagnostics.UnreachableException(),
    };

    private static HousingOffer ReadOffer(OfferPayload offer)
    {
        var details = new OfferDetails(offer.Id, Storage.Value(StudentId.Create(offer.Student)),
            Storage.Value(DormitoryPoolId.Parse(offer.Pool)), Storage.Value(OfferWindow.Create(offer.OpensAt, offer.ExpiresAt)));
        return (offer.Phase, offer.PaymentId) switch
        {
            (nameof(HousingOffer.Open), null) => new HousingOffer.Open(details),
            (nameof(HousingOffer.Accepted), { } id) when id != Guid.Empty => new HousingOffer.Accepted(details, id),
            (nameof(HousingOffer.Declined), null) => new HousingOffer.Declined(details),
            (nameof(HousingOffer.Expired), null) => new HousingOffer.Expired(details),
            _ => throw Storage.Invalid(nameof(OfferPayload.Phase)),
        };
    }

    private sealed record QuotaPayload(string Pool, int Capacity);
    private sealed record CandidatePayload(Guid Id, Guid Student, decimal Score, DateTimeOffset SubmittedAt,
        IReadOnlyList<string> Preferences);
    private sealed record OfferPayload(Guid Id, Guid Student, string Pool, DateTimeOffset OpensAt,
        DateTimeOffset ExpiresAt, string Phase, Guid? PaymentId);
    private sealed record RoundPayload(DateTimeOffset OffersCloseAt, TimeSpan OfferLifetime, decimal RequiredFee,
        IReadOnlyList<QuotaPayload> Quotas, IReadOnlyList<CandidatePayload> Candidates, IReadOnlyList<OfferPayload> Offers);
}
