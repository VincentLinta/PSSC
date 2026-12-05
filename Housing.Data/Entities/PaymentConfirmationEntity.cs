namespace Housing.Data.Entities;

/// <summary>EF storage for payment facts attested by the local payment adapter.</summary>
internal sealed class PaymentConfirmationEntity
{
    public Guid Id { get; set; }
    public Guid RoundId { get; set; }
    public Guid OfferId { get; set; }
    public Guid StudentId { get; set; }
    public decimal Amount { get; set; }
    public DateTimeOffset ConfirmedAt { get; set; }
}
