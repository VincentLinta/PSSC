using Housing.Functional;

namespace Housing.Domain.ValueObjects;

/// <summary>The inclusive start and exclusive expiry of an offer.</summary>
public sealed record OfferWindow
{
    private OfferWindow(DateTimeOffset opensAt, DateTimeOffset expiresAt) =>
        (OpensAt, ExpiresAt) = (opensAt, expiresAt);

    /// <summary>When the offer became active.</summary>
    public DateTimeOffset OpensAt { get; }

    /// <summary>The instant at which the offer expires.</summary>
    public DateTimeOffset ExpiresAt { get; }

    /// <summary>Validates a nonempty window.</summary>
    public static Result<OfferWindow, OfferWindowError> Create(DateTimeOffset opensAt, DateTimeOffset expiresAt) =>
        opensAt < expiresAt ? new Result<OfferWindow, OfferWindowError>.Ok(new(opensAt, expiresAt))
            : new Result<OfferWindow, OfferWindowError>.Error(new());

    /// <summary>Checks the active window at the given instant.</summary>
    public bool Contains(DateTimeOffset now) => now >= OpensAt && now < ExpiresAt;

    /// <inheritdoc />
    public override string ToString() => FormattableString.Invariant($"{OpensAt:O}/{ExpiresAt:O}");
}

/// <summary>The start did not precede the expiry.</summary>
public sealed record OfferWindowError;
