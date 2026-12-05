namespace Housing.Data.Queries;

/// <summary>Read-only projections for HTTP resource queries.</summary>
public interface IHousingQueries
{
    /// <summary>Finds one application, optionally restricted to its owner.</summary>
    Task<ApplicationRow?> FindApplicationAsync(Guid id, Guid? studentId, CancellationToken ct);

    /// <summary>Lists candidates delivered to the allocation context.</summary>
    Task<IReadOnlyList<CandidateRow>> ListCandidatesAsync(Guid roundId, CancellationToken ct);

    /// <summary>Finds a round, optionally restricting the offers to those of one student.</summary>
    Task<AllocationRoundRow?> FindRoundAsync(Guid id, Guid? studentId, CancellationToken ct);

    /// <summary>Finds a published right and its current assignment, if any.</summary>
    Task<PlacementRow?> FindPlacementAsync(Guid id, CancellationToken ct);

    /// <summary>Finds an attestation previously entered by the payment adapter.</summary>
    Task<PaymentRow?> FindPaymentAsync(Guid id, CancellationToken ct);
}

/// <summary>The publicly queryable fields of an application.</summary>
public sealed record ApplicationRow(Guid Id, Guid RoundId, string Phase, DateTimeOffset SubmittedAt, decimal? Score);

/// <summary>A registered candidate in the allocation context.</summary>
public sealed record CandidateRow(Guid ApplicationId, Guid StudentId, decimal Score, DateTimeOffset SubmittedAt);

/// <summary>An offer in the round read model, excluding payment details.</summary>
public sealed record OfferRow(Guid Id, Guid StudentId, string PoolCode, string Phase, DateTimeOffset ExpiresAt);

/// <summary>An allocation round with the offers visible to the caller.</summary>
public sealed record AllocationRoundRow(Guid Id, string Phase, DateOnly StartsOn, DateOnly EndsBefore,
    DateTimeOffset OffersCloseAt, decimal RequiredFee, IReadOnlyList<OfferRow> Offers);

/// <summary>A housing right and its current bed, if the resident has arrived.</summary>
public sealed record PlacementRow(Guid AllocationId, Guid RoundId, Guid StudentId, string PoolCode,
    DateOnly StartsOn, DateOnly EndsBefore, string? BedCode, DateTimeOffset? PlacedAt);

/// <summary>A recorded payment attestation.</summary>
public sealed record PaymentRow(Guid Id, Guid RoundId, Guid OfferId, Guid StudentId, decimal Amount,
    DateTimeOffset ConfirmedAt);
