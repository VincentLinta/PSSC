using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Housing.Domain.Errors;
using Housing.Domain.States;
using Housing.Domain.ValueObjects;
using Housing.Functional;

namespace Housing.Domain.Operations;

/// <summary>Initial registration of a housing application.</summary>
public static class ApplicationRegistration
{
    extension(HousingApplication.Unvalidated state)
    {
        /// <summary>Validates identifiers, the admission window, and the dossier.</summary>
        public Result<HousingApplication.Registered, WorkflowError> Register(
            AdmissionRules rules, bool alreadyRegistered, DateTimeOffset now)
        {
            var command = state.Command;
            var student = StudentId.Create(command.StudentId);
            var preferences = DormitoryPreferences.Create(command.Preferences);
            bool validDocuments = AreValidDocuments(command.Documents);
            bool knownPools = preferences is not Result<DormitoryPreferences, DormitoryPreferencesError>.Ok parsed
                || parsed.Value.Pools.All(rules.Pools.Contains);
            return Rules.Check(
                (command.ApplicationId != Guid.Empty, "applicationId", "An application ID is required."),
                (command.RoundId != Guid.Empty, "roundId", "An admission round is required."),
                (now >= rules.OpensAt && now < rules.ClosesAt, "roundId", "Admissions are closed."),
                (!alreadyRegistered, "studentId", "The student already has an application in this round."),
                (student is Result<StudentId, StudentIdError>.Ok, "studentId", "A student ID is required."),
                (preferences is Result<DormitoryPreferences, DormitoryPreferencesError>.Ok, "preferences",
                    "Provide 1 to 20 distinct, valid pool codes."),
                (knownPools, "preferences", "All preferred pools must exist."),
                (validDocuments, "documents", "Provide 1 to 20 distinct document references (1 to 120 characters each)."))
                .Map(_ => new HousingApplication.Registered(new(command.ApplicationId, command.RoundId,
                    student.GetValueOrThrow(_ => new InvalidOperationException("Validated student ID was lost.")), now,
                    preferences.GetValueOrThrow(_ => new InvalidOperationException("Validated preferences were lost.")),
                    command.Documents!.Select(document => document!.Trim()).ToImmutableArray())));
        }
    }

    private static bool AreValidDocuments([NotNullWhen(true)] IReadOnlyList<string?>? documents) =>
        documents is { Count: > 0 and <= 20 }
        && documents.All(document => document?.Trim() is { Length: > 0 and <= 120 })
        && documents.Select(document => document!.Trim()).Distinct(StringComparer.Ordinal).Count() == documents.Count;
}
