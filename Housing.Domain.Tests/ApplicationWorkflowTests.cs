using Housing.Domain.Commands;
using Housing.Domain.Errors;
using Housing.Domain.Repositories;
using Housing.Domain.States;
using Housing.Domain.ValueObjects;
using Housing.Domain.Workflows;

namespace Housing.Domain.Tests;

/// <summary>Application lifecycle behavior independent of persistence or HTTP.</summary>
public sealed class ApplicationWorkflowTests
{
    private static readonly AdmissionRules Admissions = new(TestData.Now.AddDays(-1), TestData.Now.AddDays(1),
        new HashSet<DormitoryPoolId> { TestData.Pool }, new("v1", 100, 4000, 20, 40, 30, 10));

    /// <summary>Scores approved evidence and returns the same event on a publication retry.</summary>
    [Fact]
    public async Task ExecuteAsync_ApprovedException_QualifiesOnceAndReplaysEvent()
    {
        var repository = new Applications();
        var workflow = new QualifyHousingApplicationWorkflow(repository, Admissions, new FixedTimeProvider(TestData.Now));
        CancellationToken ct = TestContext.Current.CancellationToken;
        var id = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        TestData.Value(await workflow.ExecuteAsync(new SubmitHousingApplicationCommand(id, TestData.Round, studentId, [" a "], ["doc"]), ct));
        TestData.Value(await workflow.ExecuteAsync(new VerifyHousingDocumentsCommand(id, 50, 8, 2000, true, true), ct));
        var blocked = TestData.Error(await workflow.ExecuteAsync(new ConfirmHousingEligibilityCommand(id), ct));
        Assert.Equal("exception", Assert.Single(blocked.ToMessages()).Code);
        Assert.Equal(2, repository.Writes);

        TestData.Value(await workflow.ExecuteAsync(new DecideHousingExceptionCommand(id, true, "Committee review"), ct));
        TestData.Value(await workflow.ExecuteAsync(new ConfirmHousingEligibilityCommand(id), ct));
        var scored = TestData.Value(await workflow.ExecuteAsync(new ScoreHousingApplicationCommand(id), ct));
        Assert.Equal(67m, scored.Score.Value);
        var qualified = TestData.Value(await workflow.ExecuteAsync(new QualifyHousingApplicationCommand(id), ct));
        var replayed = TestData.Value(await workflow.ExecuteAsync(new QualifyHousingApplicationCommand(id), ct));
        Assert.Equal(qualified, replayed);
        Assert.Equal(studentId, qualified.Student.Value);
        Assert.Equal("A", Assert.Single(qualified.Preferences).Value);
        Assert.Equal(6, repository.Writes);
    }

    /// <summary>Reports multiple dossier validation failures without advancing state.</summary>
    [Fact]
    public async Task ExecuteAsync_InvalidEvidence_ReturnsAllErrorsWithoutSaving()
    {
        var repository = new Applications();
        var workflow = new QualifyHousingApplicationWorkflow(repository, Admissions, new FixedTimeProvider(TestData.Now));
        CancellationToken ct = TestContext.Current.CancellationToken;
        var id = Guid.NewGuid();
        TestData.Value(await workflow.ExecuteAsync(new SubmitHousingApplicationCommand(id, TestData.Round,
            Guid.NewGuid(), ["A"], ["doc"]), ct));
        var result = await workflow.ExecuteAsync(new VerifyHousingDocumentsCommand(id, -1, 11, -1, null, null), ct);
        var errors = Assert.IsType<WorkflowError.Validation>(TestData.Error(result));
        Assert.Equal(["distanceKm", "gradeAverage", "monthlyIncome", "requiresException", "hasSpecialCircumstances"],
            errors.Violations.Select(error => error.Code));
        Assert.IsType<HousingApplication.Registered>(repository.Current);
        Assert.Equal(1, repository.Writes);
    }

    /// <summary>Rejects duplicates after normalization, not merely byte-for-byte duplicates.</summary>
    [Fact]
    public void Publish_CaseEquivalentPreferences_RejectsDossier()
    {
        var command = new SubmitHousingApplicationCommand(Guid.NewGuid(), TestData.Round, Guid.NewGuid(), ["A", " a "], ["doc"]);
        var error = TestData.Error(QualifyHousingApplicationWorkflow.Publish(command, Admissions, false, TestData.Now));
        Assert.Equal("preferences", Assert.Single(error.ToMessages()).Code);
    }

    private sealed class Applications : IApplicationsRepository
    {
        internal HousingApplication? Current { get; private set; }
        internal int Writes { get; private set; }

        public Task<bool> IsRegisteredAsync(Guid roundId, Guid studentId, CancellationToken ct) => Task.FromResult(false);
        public Task<HousingApplication?> FindAsync(Guid id, CancellationToken ct) => Task.FromResult(Current);

        public Task SaveAsync(HousingApplication state, CancellationToken ct)
        {
            Current = state;
            Writes++;
            return Task.CompletedTask;
        }
    }
}
