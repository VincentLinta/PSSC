using System.Collections.Immutable;
using Housing.Domain.States;

namespace Housing.Domain.Operations;

/// <summary>Establishes a stable candidate order.</summary>
public static class CandidateRanking
{
    extension(HousingAllocationRound.Validated state)
    {
        /// <summary>Ranks by descending score, earliest submission, then application ID.</summary>
        public HousingAllocationRound.Ranked Rank() => new(state.Plan, state.Candidates
            .OrderByDescending(candidate => candidate.Score.Value)
            .ThenBy(candidate => candidate.SubmittedAt)
            .ThenBy(candidate => candidate.ApplicationId)
            .ToImmutableArray());
    }
}
