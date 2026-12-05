using Housing.Domain.Events;
using Housing.Domain.States;

namespace Housing.Domain.Operations;

/// <summary>Approves the scored application and projects its outcome.</summary>
public static class ApplicationQualification
{
    extension(HousingApplication.Scored state)
    {
        /// <summary>Fixes the approved score and the time it became final.</summary>
        public HousingApplication.Qualified Qualify(DateTimeOffset now) =>
            new(state.Dossier, state.Score, state.PolicyVersion, now);
    }

    extension(HousingApplication.Qualified state)
    {
        /// <summary>Produces the data necessary for ranking the candidate.</summary>
        public HousingApplicationQualifiedEvent ToEvent() =>
            new(state.Dossier.Id, state.Dossier.RoundId, state.Dossier.Student, state.Score,
                state.Dossier.SubmittedAt, state.Dossier.Preferences.Pools);
    }
}
