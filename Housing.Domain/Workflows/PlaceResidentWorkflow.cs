using Housing.Domain.Commands;
using Housing.Domain.Errors;
using Housing.Domain.Events;
using Housing.Domain.Operations;
using Housing.Domain.Repositories;
using Housing.Domain.States;
using Housing.Functional;

namespace Housing.Domain.Workflows;

/// <summary>Places a resident or transfers their existing stay atomically.</summary>
public sealed class PlaceResidentWorkflow(IStaysRepository repository, HousingInventory inventory, TimeProvider clock)
{
    /// <summary>Runs all five pure placement operations.</summary>
    public static Result<DormStay.Occupied, WorkflowError> Publish(PlaceResidentCommand command,
        PlacementAvailability availability, HousingInventory inventory, DateTimeOffset now) =>
        new DormStay.Unvalidated(command)
            .Authorize(availability.Right, availability.Current, now)
            .Bind(authorized => authorized.Select(inventory, availability.Unavailable))
            .Map(selected => selected.Prepare(now))
            .Bind(prepared => prepared.Verify())
            .Map(verified => verified.Place());

    /// <summary>Loads the proposal inputs, persists on success, and emits the local event.</summary>
    public async Task<Result<ResidentPlacedEvent, WorkflowError>> ExecuteAsync(PlaceResidentCommand command, CancellationToken ct)
    {
        var available = await repository.LoadAsync(command.AllocationId, ct);
        var result = Publish(command, available, inventory, clock.GetUtcNow());
        if (result is Result<DormStay.Occupied, WorkflowError>.Ok success)
        {
            var saved = await repository.SaveAsync(success.Value, ct);
            return saved.Map(_ => success.Value.ToEvent());
        }

        return result.Map(occupied => occupied.ToEvent());
    }
}
