using Housing.Functional;

namespace Housing.Domain.ValueObjects;

/// <summary>Identifies a student across the housing contexts.</summary>
public sealed record StudentId
{
    private StudentId(Guid value) => Value = value;

    /// <summary>The stable identifier of the authenticated student.</summary>
    public Guid Value { get; }

    /// <summary>Rejects an empty student identifier.</summary>
    public static Result<StudentId, StudentIdError> Create(Guid value) => value != Guid.Empty
        ? new Result<StudentId, StudentIdError>.Ok(new(value))
        : new Result<StudentId, StudentIdError>.Error(new());

    /// <inheritdoc />
    public override string ToString() => Value.ToString("D");
}

/// <summary>The supplied student identifier was empty.</summary>
public sealed record StudentIdError;
