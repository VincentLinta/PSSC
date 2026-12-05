using System.Security.Claims;
using Housing.Api.Authentication;
using Housing.Api.Mapping;
using Housing.Api.Messaging;
using Housing.Api.Models;
using Housing.Data.Queries;
using Housing.Domain.Commands;
using Housing.Domain.Errors;
using Housing.Domain.States;
using Housing.Domain.Workflows;
using Housing.Events;
using Housing.Functional;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

namespace Housing.Api.Endpoints;

internal static class AllocationEndpoints
{
    internal static void MapAllocationRounds(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/housing/rounds/{id:guid}").WithTags("Allocation and offers");
        var administrators = group.MapGroup("").RequireAuthorization(policy => policy.RequireRole(LocalRoles.Administrator));
        administrators.MapPost("/", StartAsync).WithName("StartHousingAllocationRound").WithSummary("Freeze and start a round")
            .WithDescription("Ranks delivered candidates and issues the first offers within the configured quotas.");
        administrators.MapGet("/candidates", CandidatesAsync).WithName("ListHousingCandidates").WithSummary("List delivered candidates")
            .WithDescription("Use this registry to check candidate delivery before starting the round.");
        group.MapGet("/", GetAsync).WithName("GetHousingAllocationRound").WithSummary("Read a round and its offers")
            .WithDescription("Students only see their own offers.")
            .RequireAuthorization(policy => policy.RequireRole(LocalRoles.Administrator, LocalRoles.Student));
        var students = group.MapGroup("/offers/{offerId:guid}").RequireAuthorization(policy => policy.RequireRole(LocalRoles.Student));
        students.MapPatch("/acceptance", AcceptAsync).WithName("AcceptHousingOffer").WithSummary("Accept an offer")
            .WithDescription("Requires a valid payment attestation matching the offer, student, and fee.");
        students.MapPatch("/decline", DeclineAsync).WithName("DeclineHousingOffer").WithSummary("Decline an offer")
            .WithDescription("Releases the place and offers it to the next compatible candidate.");
        administrators.MapPatch("/offers/{offerId:guid}/expiry", ExpireAsync).WithName("ExpireHousingOffer")
            .WithSummary("Expire an overdue offer").WithDescription("Releases the place after the deadline and refills it if time allows.");
        administrators.MapPatch("/finalization", FinalizeAsync).WithName("FinalizeHousingAllocationRound")
            .WithSummary("Publish confirmed allocations").WithDescription("Finalizes the round once decisions are closed.");
    }

    private static async Task<Results<Created<HousingRoundStatusResponse>, ValidationProblem>> StartAsync(
        Guid id, StartHousingAllocationRoundRequest request, AllocateHousingPlacesWorkflow workflow, CancellationToken ct)
    {
        var command = new StartHousingAllocationRoundCommand(id, request.StartsOn.GetValueOrDefault(), request.EndsBefore.GetValueOrDefault(),
            request.OffersCloseAt.GetValueOrDefault(), request.OfferLifetimeMinutes.GetValueOrDefault(),
            request.RequiredFee.GetValueOrDefault(),
            request.Quotas?.Select(quota => quota is null ? null : new RequestedPoolQuota(quota.PoolCode, quota.Capacity)).ToArray());
        var result = await workflow.ExecuteAsync(command, ct);
        return result.Match<Results<Created<HousingRoundStatusResponse>, ValidationProblem>>(
            state => TypedResults.Created($"/housing/rounds/{id:D}", Status(id, state)),
            error => error.ToValidationProblem());
    }

    private static async Task<Ok<IReadOnlyList<HousingCandidateResponse>>> CandidatesAsync(
        Guid id, IHousingQueries queries, CancellationToken ct) =>
        TypedResults.Ok<IReadOnlyList<HousingCandidateResponse>>((await queries.ListCandidatesAsync(id, ct))
            .Select(candidate => new HousingCandidateResponse(candidate.ApplicationId, candidate.StudentId,
                candidate.Score, candidate.SubmittedAt)).ToArray());

    private static async Task<Results<Ok<HousingAllocationRoundResponse>, NotFound>> GetAsync(
        Guid id, ClaimsPrincipal caller, IHousingQueries queries, CancellationToken ct)
    {
        var row = await queries.FindRoundAsync(id, LocalRoles.StudentFilter(caller), ct);
        return row is null ? TypedResults.NotFound() : TypedResults.Ok(new HousingAllocationRoundResponse(
            row.Id, row.Phase, row.StartsOn, row.EndsBefore, row.OffersCloseAt, row.RequiredFee,
            row.Offers.Select(offer => new HousingOfferResponse(offer.Id, offer.StudentId, offer.PoolCode, offer.Phase,
                offer.ExpiresAt)).ToArray()));
    }

    private static async Task<Results<Ok<HousingRoundStatusResponse>, ValidationProblem>> AcceptAsync(Guid id, Guid offerId,
        AcceptHousingOfferRequest request, ClaimsPrincipal caller, AllocateHousingPlacesWorkflow workflow, CancellationToken ct) =>
        ToDecisionResponse(id, await workflow.ExecuteAsync(new AcceptHousingOfferCommand(
            id, offerId, LocalRoles.Subject(caller), request.PaymentId.GetValueOrDefault()), ct));

    private static async Task<Results<Ok<HousingRoundStatusResponse>, ValidationProblem>> DeclineAsync(Guid id, Guid offerId,
        ClaimsPrincipal caller, AllocateHousingPlacesWorkflow workflow, CancellationToken ct) =>
        ToDecisionResponse(id, await workflow.ExecuteAsync(new DeclineHousingOfferCommand(id, offerId, LocalRoles.Subject(caller)), ct));

    private static async Task<Results<Ok<HousingRoundStatusResponse>, ValidationProblem>> ExpireAsync(
        Guid id, Guid offerId, AllocateHousingPlacesWorkflow workflow, CancellationToken ct) =>
        ToDecisionResponse(id, await workflow.ExecuteAsync(new ExpireHousingOfferCommand(id, offerId), ct));

    private static async Task<Results<Ok<HousingAllocationsResponse>, ValidationProblem>> FinalizeAsync(Guid id,
        AllocateHousingPlacesWorkflow workflow, IEventSender sender, IOptions<MessagingOptions> messaging, CancellationToken ct)
    {
        var result = await workflow.ExecuteAsync(new FinalizeHousingAllocationRoundCommand(id), ct);
        return await result.Match<Task<Results<Ok<HousingAllocationsResponse>, ValidationProblem>>>(
            async @event =>
            {
                await sender.SendAsync(new(messaging.Value.AllocationsTopic), @event.ToIntegrationEvent(), ct);
                return TypedResults.Ok(new HousingAllocationsResponse(@event.RoundId,
                    @event.Allocations.Select(right => right.Id).ToArray(), @event.UnfilledByPool));
            },
            error => Task.FromResult<Results<Ok<HousingAllocationsResponse>, ValidationProblem>>(error.ToValidationProblem()));
    }

    private static Results<Ok<HousingRoundStatusResponse>, ValidationProblem> ToDecisionResponse(
        Guid id, Result<HousingAllocationRound, WorkflowError> result) =>
        result.Match<Results<Ok<HousingRoundStatusResponse>, ValidationProblem>>(
            state => TypedResults.Ok(Status(id, state)), error => error.ToValidationProblem());

    private static HousingRoundStatusResponse Status(Guid id, HousingAllocationRound state) => new(id, state.GetType().Name);
}
