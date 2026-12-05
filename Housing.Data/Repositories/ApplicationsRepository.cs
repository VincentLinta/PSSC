using Housing.Data.Entities;
using Housing.Domain.Repositories;
using Housing.Domain.States;
using Housing.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace Housing.Data.Repositories;

internal sealed class ApplicationsRepository(HousingContext db) : IApplicationsRepository
{
    public async Task<bool> IsRegisteredAsync(Guid roundId, Guid studentId, CancellationToken ct) =>
        await db.Applications.AsNoTracking().AnyAsync(row => row.RoundId == roundId && row.StudentId == studentId, ct);

    public async Task<HousingApplication?> FindAsync(Guid id, CancellationToken ct)
    {
        var row = await db.Applications.FindAsync([id], ct);
        if (row is null)
        {
            return null;
        }

        var payload = Storage.Read<ApplicationPayload>(row.DossierJson);
        var dossier = new ApplicationDossier(row.Id, row.RoundId, Storage.Value(StudentId.Create(row.StudentId)),
            row.SubmittedAt, Storage.Value(DormitoryPreferences.Create(payload.Preferences)), payload.Documents);
        return row.Phase switch
        {
            nameof(HousingApplication.Registered) => new HousingApplication.Registered(dossier),
            nameof(HousingApplication.EvidenceVerified) when payload.Evidence is { } evidence =>
                new HousingApplication.EvidenceVerified(dossier, evidence, payload.Decision),
            nameof(HousingApplication.Eligible) when payload is { Evidence: { } evidence, Policy: { } policy } =>
                new HousingApplication.Eligible(dossier, evidence, policy),
            nameof(HousingApplication.Scored) when row.Score is { } score && payload.Policy is { } policy =>
                new HousingApplication.Scored(dossier, Storage.Value(HousingScore.Create(score)), policy.Version),
            nameof(HousingApplication.Qualified) when row.Score is { } score
                && payload is { Policy: { } policy, QualifiedAt: { } approved } =>
                new HousingApplication.Qualified(dossier, Storage.Value(HousingScore.Create(score)), policy.Version, approved),
            _ => throw Storage.Invalid(nameof(HousingApplicationEntity.Phase)),
        };
    }

    public async Task SaveAsync(HousingApplication state, CancellationToken ct)
    {
        switch (state)
        {
            case HousingApplication.Registered(var dossier):
                db.Applications.Add(new()
                {
                    Id = dossier.Id,
                    RoundId = dossier.RoundId,
                    StudentId = dossier.Student.Value,
                    SubmittedAt = dossier.SubmittedAt,
                    Phase = nameof(HousingApplication.Registered),
                    DossierJson = Storage.Write(new ApplicationPayload(dossier.Documents,
                        dossier.Preferences.Pools.Select(pool => pool.Value).ToArray())),
                });
                break;
            case HousingApplication.EvidenceVerified(var dossier, var evidence, var decision):
                Update(dossier.Id, nameof(HousingApplication.EvidenceVerified),
                    payload => payload with { Evidence = evidence, Decision = decision });
                break;
            case HousingApplication.Eligible(var dossier, _, var policy):
                Update(dossier.Id, nameof(HousingApplication.Eligible), payload => payload with { Policy = policy });
                break;
            case HousingApplication.Scored(var dossier, var score, _):
                Update(dossier.Id, nameof(HousingApplication.Scored), payload => payload).Score = score.Value;
                break;
            case HousingApplication.Qualified(var dossier, _, _, var qualifiedAt):
                Update(dossier.Id, nameof(HousingApplication.Qualified), payload => payload with { QualifiedAt = qualifiedAt });
                break;
            default:
                throw new InvalidOperationException("Only a completed application transition can be persisted.");
        }

        await db.SaveChangesAsync(ct);
    }

    private HousingApplicationEntity Update(Guid id, string phase, Func<ApplicationPayload, ApplicationPayload> transition)
    {
        var row = db.Applications.Local.SingleOrDefault(row => row.Id == id)
            ?? throw new InvalidOperationException("The application was not loaded before updating it.");
        row.DossierJson = Storage.Write(transition(Storage.Read<ApplicationPayload>(row.DossierJson)));
        row.Phase = phase;
        return row;
    }

    private sealed record ApplicationPayload(IReadOnlyList<string> Documents, IReadOnlyList<string> Preferences,
        VerifiedEvidence? Evidence = null, ExceptionDecision? Decision = null, ScoringPolicy? Policy = null,
        DateTimeOffset? QualifiedAt = null);
}
