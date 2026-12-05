using Housing.Contracts.Events;
using Housing.Data.Repositories;
using Housing.Domain.States;
using Housing.Domain.ValueObjects;
using Housing.Events;
using Housing.Functional;

namespace Housing.EventProcessor.Handlers;

internal sealed partial class HousingAllocationsPublishedEventHandler(IHousingImports imports,
    ILogger<HousingAllocationsPublishedEventHandler> logger) : IEventHandler<HousingAllocationsPublishedEvent>
{
    public async Task<EventProcessingResult> HandleAsync(HousingAllocationsPublishedEvent @event, CancellationToken ct)
    {
        if (@event.RoundId == Guid.Empty || @event.Allocations is null)
        {
            return Reject(@event.RoundId);
        }

        var rights = new List<HousingRight>(@event.Allocations.Count);
        var ids = new HashSet<Guid>();
        var students = new HashSet<Guid>();
        HousingPeriod? period = null;
        foreach (var allocation in @event.Allocations)
        {
            if (allocation is null || allocation.Id == Guid.Empty || !ids.Add(allocation.Id)
                || !students.Add(allocation.StudentId)
                || StudentId.Create(allocation.StudentId) is not Result<StudentId, StudentIdError>.Ok student
                || DormitoryPoolId.Parse(allocation.PoolCode) is not Result<DormitoryPoolId, DormitoryPoolIdError>.Ok pool
                || HousingPeriod.Create(allocation.StartsOn, allocation.EndsBefore) is not Result<HousingPeriod, HousingPeriodError>.Ok term
                || (period is not null && period != term.Value))
            {
                return Reject(@event.RoundId);
            }

            period = term.Value;
            rights.Add(new(allocation.Id, @event.RoundId, student.Value, pool.Value, term.Value));
        }

        return await imports.RegisterRightsAsync(rights, ct) ? EventProcessingResult.Completed : Reject(@event.RoundId);
    }

    private EventProcessingResult Reject(Guid roundId)
    {
        LogRejected(logger, roundId);
        return EventProcessingResult.Failed;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Allocations for round {RoundId} are invalid or disagree with existing rights.")]
    private static partial void LogRejected(ILogger logger, Guid roundId);
}
