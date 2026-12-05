using Housing.Functional;

namespace Housing.Domain.ValueObjects;

/// <summary>The canonical code of a housing quota and its corresponding bed inventory.</summary>
public sealed record DormitoryPoolId
{
    private DormitoryPoolId(string value) => Value = value;

    /// <summary>The uppercase pool code.</summary>
    public string Value { get; private init => field = value.Trim().ToUpperInvariant(); }

    /// <summary>Parses an alphanumeric code with optional interior hyphens.</summary>
    public static Result<DormitoryPoolId, DormitoryPoolIdError> Parse(string? raw) =>
        HousingCode.IsValid(raw)
            ? new Result<DormitoryPoolId, DormitoryPoolIdError>.Ok(new(raw))
            : new Result<DormitoryPoolId, DormitoryPoolIdError>.Error(new());

    /// <inheritdoc />
    public override string ToString() => Value;
}

/// <summary>The pool code had an invalid format.</summary>
public sealed record DormitoryPoolIdError;

internal static class HousingCode
{
    internal static bool IsValid([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] string? raw)
    {
        string? value = raw?.Trim();
        return value is { Length: > 0 and <= 32 }
            && char.IsAsciiLetterOrDigit(value[0]) && char.IsAsciiLetterOrDigit(value[^1])
            && value.All(character => char.IsAsciiLetterOrDigit(character) || character == '-');
    }
}
