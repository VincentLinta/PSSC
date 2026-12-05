using Housing.Functional;

namespace Housing.Domain.ValueObjects;

/// <summary>A reference to documented handover or release of inventory.</summary>
public sealed record HandoverReceiptId
{
    private HandoverReceiptId(Guid value) => Value = value;

    /// <summary>The reference provided by the authorized housing operator.</summary>
    public Guid Value { get; }

    /// <summary>Requires a nonempty receipt reference.</summary>
    public static Result<HandoverReceiptId, HandoverReceiptIdError> Create(Guid? value) =>
        value is { } id && id != Guid.Empty
            ? new Result<HandoverReceiptId, HandoverReceiptIdError>.Ok(new(id))
            : new Result<HandoverReceiptId, HandoverReceiptIdError>.Error(new());

    /// <inheritdoc />
    public override string ToString() => Value.ToString("D");
}

/// <summary>The supplied receipt reference was missing or empty.</summary>
public sealed record HandoverReceiptIdError;
