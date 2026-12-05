using System.Collections.Immutable;
using Housing.Domain.States;
using Housing.Domain.ValueObjects;

namespace Housing.Domain.Operations;

/// <summary>Reserves the next available places without overselling a quota.</summary>
public static class OfferIssuing
{
    extension(HousingAllocationRound.Ranked state)
    {
        /// <summary>Issues the initial offers in rank and preference order.</summary>
        public HousingAllocationRound.OffersOpen Issue(DateTimeOffset now) =>
            new(Fill(new(state.Plan, state.Candidates, []), now));
    }

    internal static AllocationLedger Fill(AllocationLedger ledger, DateTimeOffset now)
    {
        if (now >= ledger.Plan.OffersCloseAt)
        {
            return ledger;
        }

        var vacancies = ledger.Plan.Quotas.ToDictionary(quota => quota.Pool, quota => quota.Capacity.Value);
        foreach (HousingOffer offer in ledger.Offers)
        {
            if (offer is HousingOffer.Open or HousingOffer.Accepted)
            {
                vacancies[offer.Details.Pool]--;
            }
        }

        var alreadyOffered = ledger.Offers.Select(offer => offer.Details.Id).ToHashSet();
        var offers = ledger.Offers.ToImmutableArray().ToBuilder();
        DateTimeOffset expires = now + ledger.Plan.OfferLifetime;
        OfferWindow window = OfferWindow.Create(now, expires < ledger.Plan.OffersCloseAt ? expires : ledger.Plan.OffersCloseAt)
            .GetValueOrThrow(_ => new InvalidOperationException("The offer window is not open."));
        foreach (QualifiedCandidate candidate in ledger.Candidates)
        {
            if (alreadyOffered.Contains(candidate.ApplicationId))
            {
                continue;
            }

            var pool = candidate.Preferences.Pools.FirstOrDefault(pool => vacancies.GetValueOrDefault(pool) > 0);
            if (pool is not null)
            {
                offers.Add(new HousingOffer.Open(new(candidate.ApplicationId, candidate.Student, pool, window)));
                vacancies[pool]--;
            }
        }

        return ledger with { Offers = offers.ToImmutable() };
    }
}
