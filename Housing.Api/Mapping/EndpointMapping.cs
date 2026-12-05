using Housing.Api.Models;
using Housing.Contracts.Events;
using Housing.Contracts.Models;
using Housing.Data.Queries;
using Housing.Domain.Errors;
using Housing.Domain.Events;
using Housing.Domain.States;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Housing.Api.Mapping;

internal static class EndpointMapping
{
    extension(WorkflowError error)
    {
        public ValidationProblem ToValidationProblem() => TypedResults.ValidationProblem(error.ToMessages()
            .GroupBy(violation => violation.Code, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Select(violation => violation.Message).ToArray(),
                StringComparer.Ordinal));
    }

    extension(ApplicationRow row)
    {
        public HousingApplicationResponse ToResponse() => new(row.Id, row.RoundId, row.Phase, row.SubmittedAt, row.Score);
    }

    extension(HousingApplicationQualifiedEvent @event)
    {
        public HousingCandidateQualifiedEvent ToIntegrationEvent() => new(@event.ApplicationId, @event.RoundId,
            @event.Student.Value, @event.Score.Value, @event.SubmittedAt,
            @event.Preferences.Select(pool => pool.Value).ToArray());
    }

    extension(HousingAllocationRoundFinalizedEvent @event)
    {
        public HousingAllocationsPublishedEvent ToIntegrationEvent() => new(@event.RoundId,
            @event.Allocations.Select(right => new ConfirmedHousingAllocation(right.Id, right.Student.Value, right.Pool.Value,
                right.Period.StartsOn, right.Period.EndsBefore)).ToArray());
    }

    internal static HousingApplicationResponse ToResponse(ApplicationDossier dossier, string phase, decimal? score = null) =>
        new(dossier.Id, dossier.RoundId, phase, dossier.SubmittedAt, score);
}
