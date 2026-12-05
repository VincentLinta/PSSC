using System.Security.Claims;
using Housing.Api.Authentication;
using Housing.Api.Mapping;
using Housing.Api.Messaging;
using Housing.Api.Models;
using Housing.Data.Queries;
using Housing.Domain.Commands;
using Housing.Domain.States;
using Housing.Domain.Workflows;
using Housing.Events;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

namespace Housing.Api.Endpoints;

internal static class ApplicationEndpoints
{
    internal static void MapApplications(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/housing/applications").WithTags("Application evaluation");
        group.MapPost("/", SubmitAsync).WithName("SubmitHousingApplication").WithSummary("Register an application")
            .WithDescription("The student submits preferences and references to their documents.")
            .RequireAuthorization(policy => policy.RequireRole(LocalRoles.Student));
        group.MapGet("/{id:guid}", GetAsync).WithName("GetHousingApplication").WithSummary("Read an application")
            .WithDescription("Students can only read their own applications.")
            .RequireAuthorization(policy => policy.RequireRole(LocalRoles.Student, LocalRoles.Administrator));
        var administrator = group.MapGroup("/{id:guid}")
            .RequireAuthorization(policy => policy.RequireRole(LocalRoles.Administrator));
        administrator.MapPatch("/verification", VerifyAsync).WithName("VerifyHousingDocuments")
            .WithSummary("Verify the dossier").WithDescription("An administrator attests to the reviewed evidence.");
        group.MapPatch("/{id:guid}/exception", DecideAsync).WithName("DecideHousingException")
            .WithSummary("Decide an eligibility exception").WithDescription("The committee records its decision and reason.")
            .RequireAuthorization(policy => policy.RequireRole(LocalRoles.Committee));
        administrator.MapPatch("/eligibility", EvaluateAsync).WithName("ConfirmHousingEligibility")
            .WithSummary("Confirm eligibility").WithDescription("Applies standard eligibility or a favorable exception decision.");
        administrator.MapPatch("/score", ScoreAsync).WithName("ScoreHousingApplication")
            .WithSummary("Calculate the score").WithDescription("Uses the regulation fixed when eligibility was confirmed.");
        administrator.MapPatch("/qualification", QualifyAsync).WithName("QualifyHousingApplication")
            .WithSummary("Qualify a scored application").WithDescription("Persists the approval, then publishes the candidate.");
    }

    private static async Task<Results<Created<HousingApplicationResponse>, ValidationProblem>> SubmitAsync(
        SubmitHousingApplicationRequest request, ClaimsPrincipal caller, QualifyHousingApplicationWorkflow workflow, CancellationToken ct)
    {
        var command = new SubmitHousingApplicationCommand(Guid.NewGuid(), request.RoundId.GetValueOrDefault(),
            LocalRoles.Subject(caller), request.Preferences, request.Documents);
        var result = await workflow.ExecuteAsync(command, ct);
        return result.Match<Results<Created<HousingApplicationResponse>, ValidationProblem>>(
            state => TypedResults.Created($"/housing/applications/{state.Dossier.Id:D}",
                EndpointMapping.ToResponse(state.Dossier, nameof(HousingApplication.Registered))),
            error => error.ToValidationProblem());
    }

    private static async Task<Results<Ok<HousingApplicationResponse>, NotFound>> GetAsync(
        Guid id, ClaimsPrincipal caller, IHousingQueries queries, CancellationToken ct)
    {
        var row = await queries.FindApplicationAsync(id, LocalRoles.StudentFilter(caller), ct);
        return row is null ? TypedResults.NotFound() : TypedResults.Ok(row.ToResponse());
    }

    private static async Task<Results<Ok<HousingApplicationResponse>, ValidationProblem>> VerifyAsync(
        Guid id, VerifyHousingDocumentsRequest request, QualifyHousingApplicationWorkflow workflow, CancellationToken ct)
    {
        var command = new VerifyHousingDocumentsCommand(id, request.DistanceKm, request.GradeAverage, request.MonthlyIncome,
            request.RequiresException, request.HasSpecialCircumstances);
        var result = await workflow.ExecuteAsync(command, ct);
        return result.Match<Results<Ok<HousingApplicationResponse>, ValidationProblem>>(
            state => TypedResults.Ok(EndpointMapping.ToResponse(state.Dossier, nameof(HousingApplication.EvidenceVerified))),
            error => error.ToValidationProblem());
    }

    private static async Task<Results<Ok<HousingApplicationResponse>, ValidationProblem>> DecideAsync(
        Guid id, DecideHousingExceptionRequest request, QualifyHousingApplicationWorkflow workflow, CancellationToken ct)
    {
        var result = await workflow.ExecuteAsync(new DecideHousingExceptionCommand(id, request.Approved, request.Reason), ct);
        return result.Match<Results<Ok<HousingApplicationResponse>, ValidationProblem>>(
            state => TypedResults.Ok(EndpointMapping.ToResponse(state.Dossier, nameof(HousingApplication.EvidenceVerified))),
            error => error.ToValidationProblem());
    }

    private static async Task<Results<Ok<HousingApplicationResponse>, ValidationProblem>> EvaluateAsync(
        Guid id, QualifyHousingApplicationWorkflow workflow, CancellationToken ct)
    {
        var result = await workflow.ExecuteAsync(new ConfirmHousingEligibilityCommand(id), ct);
        return result.Match<Results<Ok<HousingApplicationResponse>, ValidationProblem>>(
            state => TypedResults.Ok(EndpointMapping.ToResponse(state.Dossier, nameof(HousingApplication.Eligible))),
            error => error.ToValidationProblem());
    }

    private static async Task<Results<Ok<HousingApplicationResponse>, ValidationProblem>> ScoreAsync(
        Guid id, QualifyHousingApplicationWorkflow workflow, CancellationToken ct)
    {
        var result = await workflow.ExecuteAsync(new ScoreHousingApplicationCommand(id), ct);
        return result.Match<Results<Ok<HousingApplicationResponse>, ValidationProblem>>(
            state => TypedResults.Ok(EndpointMapping.ToResponse(state.Dossier, nameof(HousingApplication.Scored), state.Score.Value)),
            error => error.ToValidationProblem());
    }

    private static async Task<Results<Ok<HousingApplicationResponse>, ValidationProblem>> QualifyAsync(
        Guid id, QualifyHousingApplicationWorkflow workflow, IEventSender sender, IOptions<MessagingOptions> messaging, CancellationToken ct)
    {
        var result = await workflow.ExecuteAsync(new QualifyHousingApplicationCommand(id), ct);
        return await result.Match<Task<Results<Ok<HousingApplicationResponse>, ValidationProblem>>>(
            async @event =>
            {
                await sender.SendAsync(new(messaging.Value.QualifiedTopic), @event.ToIntegrationEvent(), ct);
                return TypedResults.Ok(new HousingApplicationResponse(@event.ApplicationId, @event.RoundId,
                    nameof(HousingApplication.Qualified), @event.SubmittedAt, @event.Score.Value));
            },
            error => Task.FromResult<Results<Ok<HousingApplicationResponse>, ValidationProblem>>(error.ToValidationProblem()));
    }
}
