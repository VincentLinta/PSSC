using System.Data;
using Housing.Data.Entities;
using Housing.Domain.States;
using Microsoft.EntityFrameworkCore;

namespace Housing.Data.Repositories;

internal sealed class HousingImports(HousingContext db) : IHousingImports
{
    public async Task<CandidateImport> RegisterCandidateAsync(QualifiedCandidate candidate, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        bool frozen = await db.Rounds.AsNoTracking().AnyAsync(row => row.Id == candidate.RoundId, ct);
        var existing = await db.Candidates.AsNoTracking().Where(row => row.ApplicationId == candidate.ApplicationId
            || (row.RoundId == candidate.RoundId && row.StudentId == candidate.Student.Value)).ToListAsync(ct);
        string preferences = Storage.Write(candidate.Preferences.Pools.Select(pool => pool.Value));
        if (existing.Count != 0)
        {
            var row = existing[0];
            return existing.Count == 1 && row.ApplicationId == candidate.ApplicationId
                && row.RoundId == candidate.RoundId && row.StudentId == candidate.Student.Value
                && row.Score == candidate.Score.Value && row.SubmittedAt == candidate.SubmittedAt
                && row.PreferencesJson == preferences ? CandidateImport.Duplicate : CandidateImport.Conflict;
        }

        if (frozen)
        {
            return CandidateImport.Frozen;
        }

        db.Candidates.Add(new()
        {
            ApplicationId = candidate.ApplicationId, RoundId = candidate.RoundId, StudentId = candidate.Student.Value,
            Score = candidate.Score.Value, SubmittedAt = candidate.SubmittedAt, PreferencesJson = preferences,
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return CandidateImport.Registered;
    }

    public async Task<bool> RegisterRightsAsync(IReadOnlyList<HousingRight> rights, CancellationToken ct)
    {
        if (rights.Count == 0)
        {
            return true;
        }

        Guid[] ids = rights.Select(right => right.Id).ToArray();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var existing = await db.Rights.AsNoTracking().Where(row => ids.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, ct);
        foreach (HousingRight right in rights)
        {
            if (existing.TryGetValue(right.Id, out var row))
            {
                if (Storage.ReadRight(row) != right)
                {
                    return false;
                }

                continue;
            }

            db.Rights.Add(new HousingRightEntity
            {
                Id = right.Id, RoundId = right.RoundId, StudentId = right.Student.Value, PoolCode = right.Pool.Value,
                StartsOn = right.Period.StartsOn, EndsBefore = right.Period.EndsBefore,
            });
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }
}
