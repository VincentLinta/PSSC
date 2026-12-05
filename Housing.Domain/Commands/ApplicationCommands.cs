namespace Housing.Domain.Commands;

/// <summary>Submits the applicant's preferences and document references.</summary>
public sealed record SubmitHousingApplicationCommand(
    Guid ApplicationId, Guid RoundId, Guid StudentId, IReadOnlyList<string?>? Preferences,
    IReadOnlyList<string?>? Documents);

/// <summary>Records the authorized reviewer's verified scoring and eligibility facts.</summary>
public sealed record VerifyHousingDocumentsCommand(
    Guid ApplicationId, decimal? DistanceKm, decimal? GradeAverage, decimal? MonthlyIncome,
    bool? RequiresException, bool? HasSpecialCircumstances);

/// <summary>Records the committee's decision and justification.</summary>
public sealed record DecideHousingExceptionCommand(Guid ApplicationId, bool? Approved, string? Reason);

/// <summary>Confirms basic eligibility or applies the committee's exception decision.</summary>
public sealed record ConfirmHousingEligibilityCommand(Guid ApplicationId);

/// <summary>Applies the scoring regulation selected during eligibility review.</summary>
public sealed record ScoreHousingApplicationCommand(Guid ApplicationId);

/// <summary>Approves publication of the scored application.</summary>
public sealed record QualifyHousingApplicationCommand(Guid ApplicationId);
