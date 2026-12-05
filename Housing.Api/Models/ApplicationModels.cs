namespace Housing.Api.Models;

/// <summary>References and preferences submitted by the authenticated student.</summary>
public sealed record SubmitHousingApplicationRequest(Guid? RoundId = null, IReadOnlyList<string?>? Preferences = null,
    IReadOnlyList<string?>? Documents = null);

/// <summary>Facts attested by an administrator after reviewing the referenced documents.</summary>
public sealed record VerifyHousingDocumentsRequest(decimal? DistanceKm = null, decimal? GradeAverage = null, decimal? MonthlyIncome = null,
    bool? RequiresException = null, bool? HasSpecialCircumstances = null);

/// <summary>A decision on an exception to ordinary eligibility.</summary>
public sealed record DecideHousingExceptionRequest(bool? Approved = null, string? Reason = null);

/// <summary>The application phase and score visible to authorized callers.</summary>
public sealed record HousingApplicationResponse(Guid Id, Guid RoundId, string Phase, DateTimeOffset SubmittedAt,
    decimal? Score);
