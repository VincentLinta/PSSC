using System.Diagnostics;

namespace Housing.Functional;

/// <summary>Contains either a successful value or an expected error.</summary>
public abstract record Result<T, TError>
{
    private Result() { }

    /// <summary>A successful result.</summary>
    public sealed record Ok(T Value) : Result<T, TError>;

    /// <summary>A failed result.</summary>
    public sealed record Error(TError Value) : Result<T, TError>;

    /// <summary>Folds both cases into one value.</summary>
    public TResult Match<TResult>(Func<T, TResult> ok, Func<TError, TResult> error) => this switch
    {
        Ok success => ok(success.Value),
        Error failure => error(failure.Value),
        _ => throw new UnreachableException(),
    };

    /// <summary>Transforms only the successful value.</summary>
    public Result<TResult, TError> Map<TResult>(Func<T, TResult> map) =>
        Match<Result<TResult, TError>>(value => new Result<TResult, TError>.Ok(map(value)),
            error => new Result<TResult, TError>.Error(error));

    /// <summary>Chains a fallible transformation.</summary>
    public Result<TResult, TError> Bind<TResult>(Func<T, Result<TResult, TError>> bind) =>
        Match(bind, error => new Result<TResult, TError>.Error(error));

    /// <summary>Transforms only the error.</summary>
    public Result<T, TResult> MapError<TResult>(Func<TError, TResult> map) =>
        Match<Result<T, TResult>>(value => new Result<T, TResult>.Ok(value),
            error => new Result<T, TResult>.Error(map(error)));

    /// <summary>Runs a side effect only on success.</summary>
    public async Task<Result<T, TError>> TapAsync(Func<T, Task> effect)
    {
        if (this is Ok success)
        {
            await effect(success.Value);
        }

        return this;
    }

    /// <summary>Extracts a value from a source that is required to be valid.</summary>
    public T GetValueOrThrow(Func<TError, Exception> exception) =>
        Match(value => value, error => throw exception(error));
}

/// <summary>The result of a successful operation without a return value.</summary>
public readonly record struct Unit;

/// <summary>Validation helpers for independent checks.</summary>
public static class Result
{
    /// <summary>Returns every failure, or success if all checks passed.</summary>
    public static Result<Unit, IReadOnlyList<TError>> Combine<TError>(
        IEnumerable<Result<Unit, TError>> checks)
    {
        IReadOnlyList<TError> errors = checks.OfType<Result<Unit, TError>.Error>()
            .Select(error => error.Value).ToArray();
        return errors.Count == 0
            ? new Result<Unit, IReadOnlyList<TError>>.Ok(default)
            : new Result<Unit, IReadOnlyList<TError>>.Error(errors);
    }
}
