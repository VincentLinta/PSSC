using Housing.Domain.ValueObjects;

namespace Housing.Domain.Events;

/// <summary>A candidate can enter allocation. No documents, incomes, or committee decisions cross the boundary.</summary>
public sealed record HousingApplicationQualifiedEvent(Guid ApplicationId, Guid RoundId, StudentId Student,
    HousingScore Score, DateTimeOffset SubmittedAt, IReadOnlyList<DormitoryPoolId> Preferences);
