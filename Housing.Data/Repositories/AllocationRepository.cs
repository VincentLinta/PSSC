using System.Data;
using Housing.Data.Entities;
using Housing.Domain.Errors;
using Housing.Domain.Repositories;
using Housing.Domain.States;
using Housing.Functional;
using Microsoft.EntityFrameworkCore;

namespace Housing.Data.Repositories;

internal sealed class AllocationRepository(HousingContext db) : IAllocationRepository, IPaymentConfirmations
{
    public async Task<IReadOnlyList<QualifiedCandidate>> GetCandidatesAsync(Guid roundId, CancellationToken ct)
    {
        var candidates = await db.Candidates.AsNoTracking().Where(row => row.RoundId == roundId).ToListAsync(ct);
        return candidates.Select(Storage.ReadCandidate).ToArray();
    }

    public async Task<HousingAllocationRound?> FindAsync(Guid roundId, CancellationToken ct)
    {
        var row = await db.Rounds.FindAsync([roundId], ct);
        return row is not null ? RoundStorage.Read(row) : null;
    }

    public async Task<Result<Unit, WorkflowError>> StartAsync(HousingAllocationRound state, int expectedCandidateCount, CancellationToken ct)
    {
        AllocationPlan plan = RoundStorage.Ledger(state).Plan;
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (await db.Rounds.AsNoTracking().AnyAsync(row => row.Id == plan.RoundId, ct))
        {
            return Conflict("roundId", "The round is already frozen.");
        }

        if (await db.Rounds.AsNoTracking().AnyAsync(row =>
                row.StartsOn < plan.Period.EndsBefore && plan.Period.StartsOn < row.EndsBefore, ct))
        {
            return Conflict("period", "Another housing round already covers part of this term.");
        }

        int actualCount = await db.Candidates.AsNoTracking().CountAsync(row => row.RoundId == plan.RoundId, ct);
        if (actualCount != expectedCandidateCount)
        {
            return Conflict("candidates", "Candidates arrived during ranking. Retry with the updated registry.");
        }

        var round = new HousingAllocationRoundEntity { Id = plan.RoundId, Phase = "", LedgerJson = "" };
        RoundStorage.Write(round, state);
        db.Rounds.Add(round);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new Result<Unit, WorkflowError>.Ok(default);
    }

    public async Task SaveAsync(HousingAllocationRound state, CancellationToken ct)
    {
        var id = RoundStorage.Ledger(state).Plan.RoundId;
        var row = db.Rounds.Local.SingleOrDefault(row => row.Id == id)
            ?? throw new InvalidOperationException("The round was not loaded before changing an offer.");
        RoundStorage.Write(row, state);
        await db.SaveChangesAsync(ct);
    }

    public async Task<PaymentConfirmation?> FindPaymentAsync(Guid id, CancellationToken ct)
    {
        var row = await db.Payments.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, ct);
        return row is null ? null : ToPayment(row);
    }

    public async Task<Result<PaymentConfirmation, WorkflowError>> RecordAsync(PaymentConfirmation confirmation, CancellationToken ct)
    {
        if (confirmation.Id == Guid.Empty || confirmation.RoundId == Guid.Empty || confirmation.OfferId == Guid.Empty
            || confirmation.StudentId == Guid.Empty || confirmation.Amount is <= 0 or > 100_000
            || decimal.Round(confirmation.Amount, 2) != confirmation.Amount)
        {
            return new Result<PaymentConfirmation, WorkflowError>.Error(new WorkflowError.Validation([
                new("payment", "All payment identifiers and a positive RON amount (at most two decimal places) are required."),
            ]));
        }

        var existing = await FindPaymentAsync(confirmation.Id, ct);
        if (existing is not null)
        {
            return existing == confirmation with { ConfirmedAt = existing.ConfirmedAt }
                ? new Result<PaymentConfirmation, WorkflowError>.Ok(existing)
                : new Result<PaymentConfirmation, WorkflowError>.Error(
                    new WorkflowError.Conflict("paymentId", "The payment reference is already registered with different details."));
        }

        db.Payments.Add(new()
        {
            Id = confirmation.Id, RoundId = confirmation.RoundId, OfferId = confirmation.OfferId,
            StudentId = confirmation.StudentId, Amount = confirmation.Amount, ConfirmedAt = confirmation.ConfirmedAt,
        });
        await db.SaveChangesAsync(ct);
        return new Result<PaymentConfirmation, WorkflowError>.Ok(confirmation);
    }

    private static PaymentConfirmation ToPayment(PaymentConfirmationEntity row) =>
        new(row.Id, row.RoundId, row.OfferId, row.StudentId, row.Amount, row.ConfirmedAt);

    private static Result<Unit, WorkflowError> Conflict(string code, string message) =>
        new Result<Unit, WorkflowError>.Error(new WorkflowError.Conflict(code, message));
}
