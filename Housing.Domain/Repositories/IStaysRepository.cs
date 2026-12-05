using Housing.Domain.Errors;
using Housing.Domain.States;
using Housing.Domain.ValueObjects;
using Housing.Functional;

namespace Housing.Domain.Repositories;

/// <summary>Persistence port for housing rights and physical occupancy.</summary>
public interface IStaysRepository
{
    /// <summary>Loads the right, existing stay, and overlapping assignments for an allocation.</summary>
    Task<PlacementAvailability> LoadAsync(Guid allocationId, CancellationToken ct);

    /// <summary>Atomically persists the new assignment and any release, rechecking availability.</summary>
    Task<Result<Unit, WorkflowError>> SaveAsync(DormStay.Occupied stay, CancellationToken ct);
}

/// <summary>The facts the placement workflow requires at decision time.</summary>
public sealed record PlacementAvailability(HousingRight? Right, DormStay.Occupied? Current, IReadOnlySet<BedId> Unavailable);
