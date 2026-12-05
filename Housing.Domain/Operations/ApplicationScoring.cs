using Housing.Domain.States;
using Housing.Domain.ValueObjects;

namespace Housing.Domain.Operations;

/// <summary>Calculates a score using the regulation fixed at eligibility.</summary>
public static class ApplicationScoring
{
    extension(HousingApplication.Eligible state)
    {
        /// <summary>Calculates bounded distance, grade, income, and special-circumstance components.</summary>
        public HousingApplication.Scored Score()
        {
            ScoringPolicy policy = state.Policy;
            VerifiedEvidence evidence = state.Evidence;
            decimal distance = Math.Min(evidence.DistanceKm, policy.DistanceCapKm) / policy.DistanceCapKm;
            decimal grade = evidence.GradeAverage / 10m;
            decimal income = 1m - Math.Min(evidence.MonthlyIncome, policy.IncomeCap) / policy.IncomeCap;
            decimal total = distance * policy.DistancePoints + grade * policy.GradePoints
                + income * policy.IncomePoints + (evidence.HasSpecialCircumstances ? policy.SpecialPoints : 0m);
            var score = HousingScore.Create(total)
                .GetValueOrThrow(_ => new InvalidOperationException("The configured scoring policy exceeds the score range."));
            return new(state.Dossier, score, policy.Version);
        }
    }
}
