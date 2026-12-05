namespace Housing.Domain.Commands;

/// <summary>A pool quota requested by the allocation operator.</summary>
public sealed record RequestedPoolQuota(string? PoolCode, int Capacity);

/// <summary>Freezes the candidate registry and starts a round of offers.</summary>
public sealed record StartHousingAllocationRoundCommand(Guid RoundId, DateOnly StartsOn, DateOnly EndsBefore,
    DateTimeOffset OffersCloseAt, int OfferLifetimeMinutes, decimal RequiredFee,
    IReadOnlyList<RequestedPoolQuota?>? Quotas);

/// <summary>Accepts the student's offer using an externally confirmed payment reference.</summary>
public sealed record AcceptHousingOfferCommand(Guid RoundId, Guid OfferId, Guid StudentId, Guid PaymentId);

/// <summary>Declines the student's active offer.</summary>
public sealed record DeclineHousingOfferCommand(Guid RoundId, Guid OfferId, Guid StudentId);

/// <summary>Expires an offer after its deadline.</summary>
public sealed record ExpireHousingOfferCommand(Guid RoundId, Guid OfferId);

/// <summary>Publishes the confirmed placements after all decisions are closed.</summary>
public sealed record FinalizeHousingAllocationRoundCommand(Guid RoundId);
