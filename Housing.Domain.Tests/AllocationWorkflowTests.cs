using Housing.Domain.Commands;
using Housing.Domain.Errors;
using Housing.Domain.Repositories;
using Housing.Domain.States;
using Housing.Domain.ValueObjects;
using Housing.Domain.Workflows;
using Housing.Functional;

namespace Housing.Domain.Tests;

/// <summary>Allocation ranking, time boundaries, and payment rules.</summary>
public sealed class AllocationWorkflowTests
{
    /// <summary>Applies deterministic tie-breaks and reassigns only to the next compatible candidate.</summary>
    [Fact]
    public async Task ExecuteAsync_DeclineAndAccept_FinalizesOnlyTheReplacement()
    {
        var chosen = Candidate("00000000-0000-0000-0000-000000000010", 90, TestData.Now.AddHours(-2), "A");
        var later = Candidate("00000000-0000-0000-0000-000000000011", 90, TestData.Now.AddHours(-1), "A");
        var sameTime = Candidate("00000000-0000-0000-0000-000000000012", 90, chosen.SubmittedAt, "A");
        var incompatible = Candidate("00000000-0000-0000-0000-000000000009", 95, TestData.Now, "B");
        var repository = new Allocation([later, incompatible, sameTime, chosen]);
        var workflow = new AllocateHousingPlacesWorkflow(repository, TestData.Inventory, new FixedTimeProvider(TestData.Now));
        CancellationToken ct = TestContext.Current.CancellationToken;
        var started = Assert.IsType<HousingAllocationRound.OffersOpen>(TestData.Value(await workflow.ExecuteAsync(Start(), ct)));
        Assert.Equal(chosen.ApplicationId, Assert.Single(started.Ledger.Offers).Details.Id);

        var afterDecline = Assert.IsType<HousingAllocationRound.OffersOpen>(TestData.Value(await workflow.ExecuteAsync(
            new DeclineHousingOfferCommand(TestData.Round, chosen.ApplicationId, chosen.Student.Value), ct)));
        var next = Assert.Single(afterDecline.Ledger.Offers.OfType<HousingOffer.Open>());
        Assert.Equal(sameTime.ApplicationId, next.Details.Id);
        var paymentId = Guid.NewGuid();
        var accept = new AcceptHousingOfferCommand(TestData.Round, sameTime.ApplicationId, sameTime.Student.Value, paymentId);
        repository.Payment = new(paymentId, TestData.Round, later.ApplicationId, sameTime.Student.Value, 80m, TestData.Now);
        var failed = TestData.Error(await workflow.ExecuteAsync(accept, ct));
        Assert.Equal("paymentId", Assert.Single(failed.ToMessages()).Code);
        Assert.Equal(2, repository.Writes);
        repository.Payment = repository.Payment with { OfferId = sameTime.ApplicationId };

        Assert.IsType<HousingAllocationRound.DecisionsClosed>(TestData.Value(await workflow.ExecuteAsync(accept, ct)));
        var finalized = TestData.Value(await workflow.ExecuteAsync(new FinalizeHousingAllocationRoundCommand(TestData.Round), ct));
        Assert.Equal(sameTime.Student, Assert.Single(finalized.Allocations).Student);
        Assert.Equal(0, finalized.UnfilledByPool["A"]);
        Assert.Equal(4, repository.Writes);

        var replayed = TestData.Value(await workflow.ExecuteAsync(new FinalizeHousingAllocationRoundCommand(TestData.Round), ct));
        Assert.Equal(finalized.Allocations, replayed.Allocations);
        Assert.Equal(4, repository.Writes);
    }

    /// <summary>Expires at the exclusive deadline without opening a new offer after global close.</summary>
    [Fact]
    public async Task ExecuteAsync_AtRoundDeadline_ExpiresWithoutRefill()
    {
        var first = Candidate("00000000-0000-0000-0000-000000000010", 80, TestData.Now, "A");
        var waiting = Candidate("00000000-0000-0000-0000-000000000011", 70, TestData.Now, "A");
        var repository = new Allocation([first, waiting]);
        var startWorkflow = new AllocateHousingPlacesWorkflow(repository, TestData.Inventory, new FixedTimeProvider(TestData.Now));
        CancellationToken ct = TestContext.Current.CancellationToken;
        var command = Start() with { OffersCloseAt = TestData.Now.AddMinutes(5) };
        var started = Assert.IsType<HousingAllocationRound.OffersOpen>(TestData.Value(await startWorkflow.ExecuteAsync(command, ct)));
        Assert.Equal(command.OffersCloseAt, Assert.Single(started.Ledger.Offers).Details.Window.ExpiresAt);
        var expiry = new ExpireHousingOfferCommand(TestData.Round, first.ApplicationId);
        Assert.IsType<WorkflowError.Validation>(TestData.Error(await startWorkflow.ExecuteAsync(expiry, ct)));

        var closeWorkflow = new AllocateHousingPlacesWorkflow(repository, TestData.Inventory, new FixedTimeProvider(command.OffersCloseAt));
        var closed = Assert.IsType<HousingAllocationRound.DecisionsClosed>(TestData.Value(await closeWorkflow.ExecuteAsync(expiry, ct)));
        Assert.IsType<HousingOffer.Expired>(Assert.Single(closed.Ledger.Offers));
    }

    private static StartHousingAllocationRoundCommand Start() => new(TestData.Round, TestData.Term.StartsOn,
        TestData.Term.EndsBefore, TestData.Now.AddHours(1), 30, 80m, [new("A", 1)]);

    private static QualifiedCandidate Candidate(string id, decimal score, DateTimeOffset submitted, string pool) =>
        new(Guid.Parse(id), TestData.Round, TestData.Value(StudentId.Create(Guid.NewGuid())), TestData.Value(HousingScore.Create(score)),
            submitted, TestData.Value(DormitoryPreferences.Create([pool])));

    private sealed class Allocation(IReadOnlyList<QualifiedCandidate> candidates) : IAllocationRepository
    {
        internal int Writes { get; private set; }
        internal PaymentConfirmation? Payment { get; set; }
        private HousingAllocationRound? Current { get; set; }

        public Task<IReadOnlyList<QualifiedCandidate>> GetCandidatesAsync(Guid roundId, CancellationToken ct) => Task.FromResult(candidates);
        public Task<HousingAllocationRound?> FindAsync(Guid roundId, CancellationToken ct) => Task.FromResult(Current);
        public Task<PaymentConfirmation?> FindPaymentAsync(Guid id, CancellationToken ct) =>
            Task.FromResult(Payment?.Id == id ? Payment : null);

        public async Task<Result<Unit, WorkflowError>> StartAsync(HousingAllocationRound state, int expectedCandidateCount,
            CancellationToken ct)
        {
            await SaveAsync(state, ct);
            return new Result<Unit, WorkflowError>.Ok(default);
        }

        public Task SaveAsync(HousingAllocationRound state, CancellationToken ct)
        {
            Current = state;
            Writes++;
            return Task.CompletedTask;
        }
    }
}
