using Housing.Domain.Commands;
using Housing.Domain.Errors;
using Housing.Domain.Events;
using Housing.Domain.Operations;
using Housing.Domain.Repositories;
using Housing.Domain.States;
using Housing.Functional;

namespace Housing.Domain.Workflows;

/// <summary>Ranks the candidates, manages offers, and finalizes an allocation round.</summary>
public sealed class AllocateHousingPlacesWorkflow(
    IAllocationRepository repository, HousingInventory inventory, TimeProvider clock)
{
    /// <summary>Validates, ranks, and issues initial offers over the frozen candidate snapshot.</summary>
    public static Result<HousingAllocationRound, WorkflowError> Publish(StartHousingAllocationRoundCommand command,
        IReadOnlyList<QualifiedCandidate> candidates, HousingInventory inventory, DateTimeOffset now) =>
        new HousingAllocationRound.Unvalidated(command)
            .Validate(candidates, inventory, now)
            .Map(validated => validated.Rank())
            .Map(ranked => ranked.Issue(now))
            .Map(OfferResolution.CloseIfSettled);

    /// <summary>Starts a round and persists the candidate order and initial offers.</summary>
    public async Task<Result<HousingAllocationRound, WorkflowError>> ExecuteAsync(
        StartHousingAllocationRoundCommand command, CancellationToken ct)
    {
        var candidates = await repository.GetCandidatesAsync(command.RoundId, ct);
        var result = Publish(command, candidates, inventory, clock.GetUtcNow());
        if (result is Result<HousingAllocationRound, WorkflowError>.Ok success)
        {
            var saved = await repository.StartAsync(success.Value, candidates.Count, ct);
            return saved.Map(_ => success.Value);
        }

        return result;
    }

    /// <summary>Confirms an offer only against trusted payment evidence.</summary>
    public async Task<Result<HousingAllocationRound, WorkflowError>> ExecuteAsync(AcceptHousingOfferCommand command, CancellationToken ct)
    {
        var payment = await repository.FindPaymentAsync(command.PaymentId, ct);
        return await ResolveAsync(command.RoundId, command.OfferId, new OfferDecision.Accept(command.StudentId, payment), ct);
    }

    /// <summary>Declines the offer and tries to fill the released place.</summary>
    public Task<Result<HousingAllocationRound, WorkflowError>> ExecuteAsync(DeclineHousingOfferCommand command, CancellationToken ct) =>
        ResolveAsync(command.RoundId, command.OfferId, new OfferDecision.Decline(command.StudentId), ct);

    /// <summary>Expires the offer and tries to fill the released place.</summary>
    public Task<Result<HousingAllocationRound, WorkflowError>> ExecuteAsync(ExpireHousingOfferCommand command, CancellationToken ct) =>
        ResolveAsync(command.RoundId, command.OfferId, new OfferDecision.Expire(), ct);

    /// <summary>Finalizes the round. A repeat can publish the same event again.</summary>
    public async Task<Result<HousingAllocationRoundFinalizedEvent, WorkflowError>> ExecuteAsync(
        FinalizeHousingAllocationRoundCommand command, CancellationToken ct)
    {
        var current = await repository.FindAsync(command.RoundId, ct);
        if (current is HousingAllocationRound.Finalized finalized)
        {
            return new Result<HousingAllocationRoundFinalizedEvent, WorkflowError>.Ok(finalized.ToEvent());
        }

        if (current is not HousingAllocationRound.DecisionsClosed closed)
        {
            return new Result<HousingAllocationRoundFinalizedEvent, WorkflowError>.Error(WrongState(current));
        }

        var next = closed.FinalizeAllocations(clock.GetUtcNow());
        await repository.SaveAsync(next, ct);
        return new Result<HousingAllocationRoundFinalizedEvent, WorkflowError>.Ok(next.ToEvent());
    }

    private async Task<Result<HousingAllocationRound, WorkflowError>> ResolveAsync(
        Guid roundId, Guid offerId, OfferDecision decision, CancellationToken ct)
    {
        var current = await repository.FindAsync(roundId, ct);
        return current is HousingAllocationRound.OffersOpen open
            ? await open.Resolve(offerId, decision, clock.GetUtcNow()).TapAsync(state => repository.SaveAsync(state, ct))
            : new Result<HousingAllocationRound, WorkflowError>.Error(WrongState(current));
    }

    private static WorkflowError WrongState(HousingAllocationRound? current) => current is null
        ? new WorkflowError.Missing("round")
        : new WorkflowError.Conflict("roundState", "The round is not in the required state.");
}
