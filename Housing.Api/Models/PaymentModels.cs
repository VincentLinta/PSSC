namespace Housing.Api.Models;

/// <summary>Payment details attested by the local payment-system role. Amounts are in RON.</summary>
public sealed record RecordPaymentConfirmationRequest(Guid? RoundId = null, Guid? OfferId = null, Guid? StudentId = null,
    decimal? Amount = null);

/// <summary>A payment attestation recorded for a single offer.</summary>
public sealed record PaymentConfirmationResponse(Guid Id, Guid RoundId, Guid OfferId, Guid StudentId, decimal Amount,
    DateTimeOffset ConfirmedAt);
