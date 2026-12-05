using Housing.Domain.Commands;
using Housing.Domain.Errors;
using Housing.Domain.States;
using Housing.Functional;

namespace Housing.Domain.Operations;

/// <summary>Checks and records the administrator's evidence review.</summary>
public static class DocumentVerification
{
    extension(HousingApplication.Registered state)
    {
        /// <summary>Collects all missing or invalid evidence facts.</summary>
        public Result<HousingApplication.EvidenceVerified, WorkflowError> Verify(VerifyHousingDocumentsCommand command) =>
            Rules.Check(
                (command.DistanceKm is >= 0 and <= 100_000, "distanceKm", "Distance must be between 0 and 100000 km."),
                (command.GradeAverage is >= 0 and <= 10, "gradeAverage", "Grade average must be between 0 and 10."),
                (command.MonthlyIncome is >= 0 and <= 1_000_000_000, "monthlyIncome", "Provide a valid monthly income."),
                (command.RequiresException.HasValue, "requiresException", "Specify whether an exception is needed."),
                (command.HasSpecialCircumstances.HasValue, "hasSpecialCircumstances", "Specify special circumstances."))
                .Map(_ => new HousingApplication.EvidenceVerified(state.Dossier,
                    new(command.DistanceKm!.Value, command.GradeAverage!.Value, command.MonthlyIncome!.Value,
                        command.RequiresException!.Value, command.HasSpecialCircumstances!.Value), null));
    }
}
