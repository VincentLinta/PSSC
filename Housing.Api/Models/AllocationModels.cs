namespace Housing.Api.Models;

/// <summary>How many places an operator allocates from a particular pool.</summary>
public sealed record HousingQuotaRequest(string? PoolCode = null, int Capacity = 0);

/// <summary>Calendar, fee in RON, and capacity of a frozen allocation round.</summary>
public sealed record StartHousingAllocationRoundRequest(DateOnly? StartsOn = null, DateOnly? EndsBefore = null,
    DateTimeOffset? OffersCloseAt = null, int? OfferLifetimeMinutes = null, decimal? RequiredFee = null,
    IReadOnlyList<HousingQuotaRequest?>? Quotas = null);

/// <summary>The pre-registered payment reference used to accept an offer.</summary>
public sealed record AcceptHousingOfferRequest(Guid? PaymentId = null);

/// <summary>An offer in the round visible to the authorized caller.</summary>
public sealed record HousingOfferResponse(Guid Id, Guid StudentId, string PoolCode, string Phase, DateTimeOffset ExpiresAt);

/// <summary>Round phase and offers visible to the caller.</summary>
public sealed record HousingAllocationRoundResponse(Guid Id, string Phase, DateOnly StartsOn, DateOnly EndsBefore,
    DateTimeOffset OffersCloseAt, decimal RequiredFee, IReadOnlyList<HousingOfferResponse> Offers);

/// <summary>The updated round phase after an operator or student command.</summary>
public sealed record HousingRoundStatusResponse(Guid Id, string Phase);

/// <summary>A candidate successfully delivered to the allocation context.</summary>
public sealed record HousingCandidateResponse(Guid ApplicationId, Guid StudentId, decimal Score, DateTimeOffset SubmittedAt);

/// <summary>The definitive round result, including unfilled places.</summary>
public sealed record HousingAllocationsResponse(Guid RoundId, IReadOnlyList<Guid> AllocationIds,
    IReadOnlyDictionary<string, int> UnfilledByPool);
