using Housing.Domain.Commands;
using Housing.Domain.Errors;
using Housing.Domain.Repositories;
using Housing.Domain.States;
using Housing.Domain.ValueObjects;
using Housing.Domain.Workflows;
using Housing.Functional;

namespace Housing.Domain.Tests;

/// <summary>Behavior of arrival and transfer proposals.</summary>
public sealed class PlacementWorkflowTests
{
    /// <summary>Preserves the original bed on rejected transfers and issues a release on success.</summary>
    [Fact]
    public async Task ExecuteAsync_Transfer_RequiresDifferentRoomAndReleaseReceipt()
    {
        var right = new HousingRight(Guid.NewGuid(), TestData.Round, TestData.Value(StudentId.Create(Guid.NewGuid())),
            TestData.Pool, TestData.Term);
        var repository = new Stays(right);
        var workflow = new PlaceResidentWorkflow(repository, TestData.Inventory, new FixedTimeProvider(TestData.Now));
        CancellationToken ct = TestContext.Current.CancellationToken;
        var arrival = new PlaceResidentCommand(right.Id, false, "A-1-1", Guid.NewGuid(), null);
        var arrived = TestData.Value(await workflow.ExecuteAsync(arrival, ct));
        Assert.Null(arrived.ReleasedBed);

        var transfer = new PlaceResidentCommand(right.Id, true, "A-1-2", Guid.NewGuid(), Guid.NewGuid());
        var sameRoom = TestData.Error(await workflow.ExecuteAsync(transfer, ct));
        Assert.Equal("bedCode", Assert.Single(sameRoom.ToMessages()).Code);
        var missingReceipt = TestData.Error(await workflow.ExecuteAsync(transfer with { BedCode = "A-2-1", ReleaseReceiptId = null }, ct));
        Assert.Equal("releaseReceiptId", Assert.Single(missingReceipt.ToMessages()).Code);
        Assert.Equal(1, repository.Writes);
        Assert.Equal("A-1-1", repository.Current?.Bed.Id.Value);

        var transferred = TestData.Value(await workflow.ExecuteAsync(transfer with { BedCode = "A-2-1" }, ct));
        Assert.Equal("A-2-1", transferred.Bed.Value);
        Assert.Equal("A-1-1", transferred.ReleasedBed?.Value);
        Assert.Equal(2, repository.Writes);
    }

    /// <summary>Refuses an otherwise valid placement in a bed already occupied in the term.</summary>
    [Fact]
    public void Publish_OverlappingBedAssignment_RejectsPlacement()
    {
        var right = new HousingRight(Guid.NewGuid(), TestData.Round, TestData.Value(StudentId.Create(Guid.NewGuid())),
            TestData.Pool, TestData.Term);
        var availability = new PlacementAvailability(right, null, new HashSet<BedId> { TestData.Inventory.Beds[0].Id });
        var command = new PlaceResidentCommand(right.Id, false, "A-1-1", Guid.NewGuid(), null);
        var error = TestData.Error(PlaceResidentWorkflow.Publish(command, availability, TestData.Inventory, TestData.Now));
        Assert.Equal("bedCode", Assert.Single(error.ToMessages()).Code);
    }

    private sealed class Stays(HousingRight right) : IStaysRepository
    {
        internal DormStay.Occupied? Current { get; private set; }
        internal int Writes { get; private set; }

        public Task<PlacementAvailability> LoadAsync(Guid allocationId, CancellationToken ct) =>
            Task.FromResult(new PlacementAvailability(right, Current, new HashSet<BedId>()));

        public Task<Result<Unit, WorkflowError>> SaveAsync(DormStay.Occupied stay, CancellationToken ct)
        {
            Current = stay;
            Writes++;
            return Task.FromResult<Result<Unit, WorkflowError>>(new Result<Unit, WorkflowError>.Ok(default));
        }
    }
}
