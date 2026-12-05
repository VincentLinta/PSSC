using System.Diagnostics;
using Housing.Functional;

namespace Housing.Domain.Errors;

/// <summary>A stable validation key and its user-facing explanation.</summary>
public sealed record RuleViolation(string Code, string Message);

/// <summary>An expected business failure, distinct from an infrastructure exception.</summary>
public abstract record WorkflowError
{
    private WorkflowError() { }

    /// <summary>One or more independent checks failed.</summary>
    public sealed record Validation(IReadOnlyList<RuleViolation> Violations) : WorkflowError;

    /// <summary>A prerequisite record does not exist.</summary>
    public sealed record Missing(string Resource) : WorkflowError;

    /// <summary>The command is incompatible with the current state.</summary>
    public sealed record Conflict(string Code, string Message) : WorkflowError;

    /// <summary>Converts a failure to field-keyed messages without exposing internal data.</summary>
    public IReadOnlyList<RuleViolation> ToMessages() => this switch
    {
        Validation validation => validation.Violations,
        Missing missing => [new(missing.Resource, $"No {missing.Resource} was found.")],
        Conflict conflict => [new(conflict.Code, conflict.Message)],
        _ => throw new UnreachableException(),
    };
}

internal static class Rules
{
    internal static Result<Unit, WorkflowError> Check(
        params (bool Valid, string Code, string Message)[] checks) =>
        Result.Combine<RuleViolation>(checks.Select(check => check.Valid
            ? new Result<Unit, RuleViolation>.Ok(default)
            : (Result<Unit, RuleViolation>)new Result<Unit, RuleViolation>.Error(
                new(check.Code, check.Message))))
            .MapError(errors => (WorkflowError)new WorkflowError.Validation(errors));
}
