using Housing.Domain.Commands;
using Housing.Domain.Errors;
using Housing.Domain.Events;
using Housing.Domain.Operations;
using Housing.Domain.Repositories;
using Housing.Domain.States;
using Housing.Functional;

namespace Housing.Domain.Workflows;

/// <summary>Registers, verifies, evaluates, scores, and qualifies an application across operator actions.</summary>
public sealed class QualifyHousingApplicationWorkflow(
    IApplicationsRepository repository, AdmissionRules rules, TimeProvider clock)
{
    /// <summary>Starts the workflow with raw submitted data.</summary>
    public static Result<HousingApplication.Registered, WorkflowError> Publish(
        SubmitHousingApplicationCommand command, AdmissionRules rules, bool alreadyRegistered, DateTimeOffset now) =>
        new HousingApplication.Unvalidated(command).Register(rules, alreadyRegistered, now);

    /// <summary>Registers a new application.</summary>
    public async Task<Result<HousingApplication.Registered, WorkflowError>> ExecuteAsync(
        SubmitHousingApplicationCommand command, CancellationToken ct)
    {
        bool exists = await repository.IsRegisteredAsync(command.RoundId, command.StudentId, ct);
        return await Publish(command, rules, exists, clock.GetUtcNow()).TapAsync(state => repository.SaveAsync(state, ct));
    }

    /// <summary>Applies the verification transition.</summary>
    public Task<Result<HousingApplication.EvidenceVerified, WorkflowError>> ExecuteAsync(
        VerifyHousingDocumentsCommand command, CancellationToken ct) =>
        TransitionAsync<HousingApplication.Registered, HousingApplication.EvidenceVerified>(
            command.ApplicationId, state => state.Verify(command), ct);

    /// <summary>Records the committee decision on the verified dossier.</summary>
    public Task<Result<HousingApplication.EvidenceVerified, WorkflowError>> ExecuteAsync(
        DecideHousingExceptionCommand command, CancellationToken ct) =>
        TransitionAsync<HousingApplication.EvidenceVerified, HousingApplication.EvidenceVerified>(
            command.ApplicationId, state => state.Decide(command), ct);

    /// <summary>Applies the eligibility transition.</summary>
    public Task<Result<HousingApplication.Eligible, WorkflowError>> ExecuteAsync(
        ConfirmHousingEligibilityCommand command, CancellationToken ct) =>
        TransitionAsync<HousingApplication.EvidenceVerified, HousingApplication.Eligible>(
            command.ApplicationId, state => state.Evaluate(rules.Scoring), ct);

    /// <summary>Calculates and persists the score.</summary>
    public Task<Result<HousingApplication.Scored, WorkflowError>> ExecuteAsync(
        ScoreHousingApplicationCommand command, CancellationToken ct) =>
        TransitionAsync<HousingApplication.Eligible, HousingApplication.Scored>(
            command.ApplicationId, state => new Result<HousingApplication.Scored, WorkflowError>.Ok(state.Score()), ct);

    /// <summary>Qualifies the dossier. A repeat returns the same event for publication retry.</summary>
    public async Task<Result<HousingApplicationQualifiedEvent, WorkflowError>> ExecuteAsync(
        QualifyHousingApplicationCommand command, CancellationToken ct)
    {
        HousingApplication? current = await repository.FindAsync(command.ApplicationId, ct);
        if (current is HousingApplication.Qualified qualified)
        {
            return new Result<HousingApplicationQualifiedEvent, WorkflowError>.Ok(qualified.ToEvent());
        }

        if (current is not HousingApplication.Scored scored)
        {
            return new Result<HousingApplicationQualifiedEvent, WorkflowError>.Error(WrongState(current));
        }

        HousingApplication.Qualified next = scored.Qualify(clock.GetUtcNow());
        await repository.SaveAsync(next, ct);
        return new Result<HousingApplicationQualifiedEvent, WorkflowError>.Ok(next.ToEvent());
    }

    private async Task<Result<TNext, WorkflowError>> TransitionAsync<TState, TNext>(
        Guid id, Func<TState, Result<TNext, WorkflowError>> transition, CancellationToken ct)
        where TState : HousingApplication where TNext : HousingApplication
    {
        HousingApplication? current = await repository.FindAsync(id, ct);
        return current is TState expected
            ? await transition(expected).TapAsync(state => repository.SaveAsync(state, ct))
            : new Result<TNext, WorkflowError>.Error(WrongState(current));
    }

    private static WorkflowError WrongState(HousingApplication? current) => current is null
        ? new WorkflowError.Missing("application")
        : new WorkflowError.Conflict("applicationState", "The application is not in the required state.");
}
