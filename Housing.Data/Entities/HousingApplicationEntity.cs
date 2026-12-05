namespace Housing.Data.Entities;

/// <summary>EF storage for the application context, separate from its lifecycle type.</summary>
internal sealed class HousingApplicationEntity
{
    public Guid Id { get; set; }
    public Guid RoundId { get; set; }
    public Guid StudentId { get; set; }
    public DateTimeOffset SubmittedAt { get; set; }
    public required string Phase { get; set; }
    public required string DossierJson { get; set; }
    public decimal? Score { get; set; }
    public byte[] Version { get; set; } = [];
}
