using Housing.Domain.States;
using Housing.Domain.ValueObjects;
using Housing.Functional;

namespace Housing.Domain.Tests;

internal static class TestData
{
    internal static readonly DateTimeOffset Now = new(2026, 9, 1, 10, 0, 0, TimeSpan.Zero);
    internal static readonly Guid Round = Guid.Parse("00000000-0000-0000-0000-000000000001");
    internal static readonly DormitoryPoolId Pool = Value(DormitoryPoolId.Parse("A"));
    internal static readonly HousingPeriod Term = Value(HousingPeriod.Create(new(2026, 9, 1), new(2026, 10, 1)));
    internal static readonly HousingInventory Inventory = new([
        new(Value(BedId.Parse("A-1-1")), "A-1", Pool),
        new(Value(BedId.Parse("A-1-2")), "A-1", Pool),
        new(Value(BedId.Parse("A-2-1")), "A-2", Pool),
        new(Value(BedId.Parse("B-1-1")), "B-1", Value(DormitoryPoolId.Parse("B"))),
    ]);

    internal static T Value<T, TError>(Result<T, TError> result) =>
        Assert.IsType<Result<T, TError>.Ok>(result).Value;

    internal static TError Error<T, TError>(Result<T, TError> result) =>
        Assert.IsType<Result<T, TError>.Error>(result).Value;
}

internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}
