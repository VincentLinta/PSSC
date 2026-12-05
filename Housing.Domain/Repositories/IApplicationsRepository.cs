using Housing.Domain.States;

namespace Housing.Domain.Repositories;

/// <summary>Persistence port for the application's lifecycle.</summary>
public interface IApplicationsRepository
{
    /// <summary>Checks the one-application-per-student rule.</summary>
    Task<bool> IsRegisteredAsync(Guid roundId, Guid studentId, CancellationToken ct);

    /// <summary>Loads the current state for a command.</summary>
    Task<HousingApplication?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>Persists the transition only if its version is still current.</summary>
    Task SaveAsync(HousingApplication state, CancellationToken ct);
}
