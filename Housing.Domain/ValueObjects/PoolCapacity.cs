using System.Globalization;
using Housing.Functional;

namespace Housing.Domain.ValueObjects;

/// <summary>The positive number of places that can be offered from a pool in one round.</summary>
public sealed record PoolCapacity
{
    private PoolCapacity(int value) => Value = value;

    /// <summary>The maximum number of active and accepted offers combined.</summary>
    public int Value { get; }

    /// <summary>Validates positive capacity.</summary>
    public static Result<PoolCapacity, PoolCapacityError> Create(int value) => value > 0
        ? new Result<PoolCapacity, PoolCapacityError>.Ok(new(value))
        : new Result<PoolCapacity, PoolCapacityError>.Error(new(value));

    /// <inheritdoc />
    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}

/// <summary>The attempted capacity was not positive.</summary>
public sealed record PoolCapacityError(int Value);
