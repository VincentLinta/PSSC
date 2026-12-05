using Housing.Domain.Commands;
using Housing.Domain.Errors;
using Housing.Domain.States;
using Housing.Functional;

namespace Housing.Domain.Operations;

/// <summary>Evaluates standard and exceptional eligibility.</summary>
public static class EligibilityEvaluation
{
    extension(HousingApplication.EvidenceVerified state)
    {
        /// <summary>Records a decision without advancing the application.</summary>
        public Result<HousingApplication.EvidenceVerified, WorkflowError> Decide(DecideHousingExceptionCommand command) =>
            Rules.Check(
                (state.Evidence.RequiresException, "exception", "This dossier does not require an exception."),
                (command.Approved.HasValue, "approved", "Provide the committee's decision."),
                (command.Reason?.Trim() is { Length: > 0 and <= 500 }, "reason", "Provide a reason of 1 to 500 characters."))
                .Map(_ => state with { Decision = new(command.Approved!.Value, command.Reason!.Trim()) });

        /// <summary>Requires a favorable committee decision when ordinary criteria are not met.</summary>
        public Result<HousingApplication.Eligible, WorkflowError> Evaluate(ScoringPolicy policy) =>
            Rules.Check((!state.Evidence.RequiresException || state.Decision is { Approved: true },
                    "exception", "A favorable committee decision is required."))
                .Map(_ => new HousingApplication.Eligible(state.Dossier, state.Evidence, policy));
    }
}
