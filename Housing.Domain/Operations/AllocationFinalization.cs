using System.Collections.Immutable;
using Housing.Domain.Events;
using Housing.Domain.States;

namespace Housing.Domain.Operations;

/// <summary>Closes a round and projects the allocation outcome.</summary>
public static class AllocationFinalization
{
    extension(HousingAllocationRound.DecisionsClosed state)
    {
        /// <summary>Fixes the allocation result.</summary>
        public HousingAllocationRound.Finalized FinalizeAllocations(DateTimeOffset now) => new(state.Ledger, now);
    }

    extension(HousingAllocationRound.Finalized state)
    {
        /// <summary>Produces the rights of accepted offers and the remaining places.</summary>
        public HousingAllocationRoundFinalizedEvent ToEvent()
        {
            var plan = state.Ledger.Plan;
            var rights = state.Ledger.Offers.OfType<HousingOffer.Accepted>()
                .Select(offer => new HousingRight(offer.Details.Id, plan.RoundId, offer.Details.Student,
                    offer.Details.Pool, plan.Period)).ToImmutableArray();
            var unfilled = plan.Quotas.ToImmutableDictionary(quota => quota.Pool.Value,
                quota => quota.Capacity.Value - rights.Count(right => right.Pool == quota.Pool), StringComparer.Ordinal);
            return new(plan.RoundId, rights, unfilled);
        }
    }
}
