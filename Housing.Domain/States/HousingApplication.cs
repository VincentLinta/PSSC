using System.Diagnostics;
using Housing.Domain.Commands;
using Housing.Domain.ValueObjects;

namespace Housing.Domain.States;

/// <summary>The lifecycle of one application in one admission round.</summary>
public abstract record HousingApplication
{
    private HousingApplication() { }

    /// <summary>Untrusted input before registration.</summary>
    public sealed record Unvalidated(SubmitHousingApplicationCommand Command) : HousingApplication;

    /// <summary>The student has registered their dossier.</summary>
    public sealed record Registered(ApplicationDossier Dossier) : HousingApplication;

    /// <summary>An administrator has verified the dossier facts.</summary>
    public sealed record EvidenceVerified(
        ApplicationDossier Dossier, VerifiedEvidence Evidence, ExceptionDecision? Decision) : HousingApplication;

    /// <summary>The application meets the standard or approved exception criteria.</summary>
    public sealed record Eligible(
        ApplicationDossier Dossier, VerifiedEvidence Evidence, ScoringPolicy Policy) : HousingApplication;

    /// <summary>The application's score and policy version are fixed.</summary>
    public sealed record Scored(ApplicationDossier Dossier, HousingScore Score, string PolicyVersion) : HousingApplication;

    /// <summary>The scored application has been approved for publication.</summary>
    public sealed record Qualified(
        ApplicationDossier Dossier, HousingScore Score, string PolicyVersion, DateTimeOffset QualifiedAt) : HousingApplication;

    /// <summary>Folds every possible lifecycle state.</summary>
    public TResult Match<TResult>(
        Func<Unvalidated, TResult> unvalidated, Func<Registered, TResult> registered,
        Func<EvidenceVerified, TResult> evidenceVerified, Func<Eligible, TResult> eligible,
        Func<Scored, TResult> scored, Func<Qualified, TResult> qualified) => this switch
    {
        Unvalidated state => unvalidated(state),
        Registered state => registered(state),
        EvidenceVerified state => evidenceVerified(state),
        Eligible state => eligible(state),
        Scored state => scored(state),
        Qualified state => qualified(state),
        _ => throw new UnreachableException(),
    };
}

/// <summary>The immutable information submitted by the applicant.</summary>
public sealed record ApplicationDossier(Guid Id, Guid RoundId, StudentId Student, DateTimeOffset SubmittedAt,
    DormitoryPreferences Preferences, IReadOnlyList<string> Documents);

/// <summary>Facts attested by the document reviewer, not accepted from the student.</summary>
public sealed record VerifiedEvidence(decimal DistanceKm, decimal GradeAverage, decimal MonthlyIncome,
    bool RequiresException, bool HasSpecialCircumstances);

/// <summary>The committee's approval or rejection and its rationale.</summary>
public sealed record ExceptionDecision(bool Approved, string Reason);

/// <summary>The approved weights, caps, and version of the regulation.</summary>
public sealed record ScoringPolicy(string Version, decimal DistanceCapKm, decimal IncomeCap,
    decimal DistancePoints, decimal GradePoints, decimal IncomePoints, decimal SpecialPoints);

/// <summary>The inputs governing submissions to the local admissions round.</summary>
public sealed record AdmissionRules(DateTimeOffset OpensAt, DateTimeOffset ClosesAt,
    IReadOnlySet<DormitoryPoolId> Pools, ScoringPolicy Scoring);
