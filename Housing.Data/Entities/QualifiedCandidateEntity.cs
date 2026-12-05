namespace Housing.Data.Entities;

/// <summary>EF projection of the candidate admitted by the application context.</summary>
internal sealed class QualifiedCandidateEntity
{
    public Guid ApplicationId { get; set; }
    public Guid RoundId { get; set; }
    public Guid StudentId { get; set; }
    public decimal Score { get; set; }
    public DateTimeOffset SubmittedAt { get; set; }
    public required string PreferencesJson { get; set; }
}
