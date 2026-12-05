using Housing.Domain.Errors;
using Housing.Domain.States;
using Housing.Functional;

namespace Housing.Domain.Repositories;

/// <summary>Persistence port for candidate snapshots, rounds, and verified payment evidence.</summary>
public interface IAllocationRepository
{
    /// <summary>Loads the registered candidates before the round is frozen.</summary>
    Task<IReadOnlyList<QualifiedCandidate>> GetCandidatesAsync(Guid roundId, CancellationToken ct);

    /// <summary>Loads the current round for a transition.</summary>
    Task<HousingAllocationRound?> FindAsync(Guid roundId, CancellationToken ct);

    /// <summary>Creates the round only if the immutable candidate snapshot is still current.</summary>
    Task<Result<Unit, WorkflowError>> StartAsync(HousingAllocationRound state, int expectedCandidateCount, CancellationToken ct);

    /// <summary>Persists a transition on an existing round.</summary>
    Task SaveAsync(HousingAllocationRound state, CancellationToken ct);

    /// <summary>Looks up a receipt confirmed by the payment adapter.</summary>
    Task<PaymentConfirmation?> FindPaymentAsync(Guid id, CancellationToken ct);
}
