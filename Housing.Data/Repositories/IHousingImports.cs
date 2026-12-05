using Housing.Domain.States;

namespace Housing.Data.Repositories;

/// <summary>Persists downstream projections from the integration consumers.</summary>
public interface IHousingImports
{
    /// <summary>Registers a qualified candidate idempotently until the allocation registry is frozen.</summary>
    Task<CandidateImport> RegisterCandidateAsync(QualifiedCandidate candidate, CancellationToken ct);

    /// <summary>Registers the final batch of housing rights once, or rejects mismatched duplicates.</summary>
    Task<bool> RegisterRightsAsync(IReadOnlyList<HousingRight> rights, CancellationToken ct);
}

/// <summary>The disposition of a candidate delivery.</summary>
public enum CandidateImport
{
    /// <summary>The projection was inserted.</summary>
    Registered,
    /// <summary>The same projection already exists.</summary>
    Duplicate,
    /// <summary>The round was frozen before this candidate arrived.</summary>
    Frozen,
    /// <summary>Existing data disagrees with the event.</summary>
    Conflict,
}
