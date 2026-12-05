using Housing.Contracts.Events;
using Housing.Data.Repositories;
using Housing.Domain.ValueObjects;
using Housing.Events;
using Housing.Functional;

namespace Housing.EventProcessor.Handlers;

internal sealed partial class HousingCandidateQualifiedEventHandler(IHousingImports imports,
    ILogger<HousingCandidateQualifiedEventHandler> logger) : IEventHandler<HousingCandidateQualifiedEvent>
{
    public async Task<EventProcessingResult> HandleAsync(HousingCandidateQualifiedEvent @event, CancellationToken ct)
    {
        if (@event.ApplicationId == Guid.Empty || @event.RoundId == Guid.Empty || @event.SubmittedAt == default
            || StudentId.Create(@event.StudentId) is not Result<StudentId, StudentIdError>.Ok student
            || HousingScore.Create(@event.Score) is not Result<HousingScore, HousingScoreError>.Ok score
            || score.Value.Value != @event.Score
            || DormitoryPreferences.Create(@event.Preferences) is not Result<DormitoryPreferences, DormitoryPreferencesError>.Ok preferences)
        {
            LogRejected(logger, @event.ApplicationId);
            return EventProcessingResult.Failed;
        }

        var outcome = await imports.RegisterCandidateAsync(new(@event.ApplicationId, @event.RoundId, student.Value,
            score.Value, @event.SubmittedAt, preferences.Value), ct);
        switch (outcome)
        {
            case CandidateImport.Registered or CandidateImport.Duplicate:
                return EventProcessingResult.Completed;
            case CandidateImport.Frozen:
                LogFrozen(logger, @event.RoundId, @event.ApplicationId);
                return EventProcessingResult.Failed;
            case CandidateImport.Conflict:
                LogRejected(logger, @event.ApplicationId);
                return EventProcessingResult.Failed;
            default:
                throw new System.Diagnostics.UnreachableException();
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Candidate {ApplicationId} is invalid or conflicts with an existing candidate.")]
    private static partial void LogRejected(ILogger logger, Guid applicationId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Candidate {ApplicationId} arrived after round {RoundId} was frozen.")]
    private static partial void LogFrozen(ILogger logger, Guid roundId, Guid applicationId);
}
