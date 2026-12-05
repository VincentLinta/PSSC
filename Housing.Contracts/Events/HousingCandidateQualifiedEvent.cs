using Housing.Events;

namespace Housing.Contracts.Events;

/// <summary>The qualified application data necessary for ranking.</summary>
public sealed record HousingCandidateQualifiedEvent(Guid ApplicationId, Guid RoundId, Guid StudentId,
    decimal Score, DateTimeOffset SubmittedAt, IReadOnlyList<string> Preferences) : IIntegrationEvent
{
    /// <inheritdoc />
    public static string EventType => "pssc.housing-candidate.qualified.v1";
}
