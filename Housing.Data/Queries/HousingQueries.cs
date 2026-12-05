using Housing.Data.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Housing.Data.Queries;

internal sealed class HousingQueries(HousingContext db) : IHousingQueries
{
    public async Task<ApplicationRow?> FindApplicationAsync(Guid id, Guid? studentId, CancellationToken ct) =>
        await db.Applications.AsNoTracking().Where(row => row.Id == id && (studentId == null || row.StudentId == studentId))
            .Select(row => new ApplicationRow(row.Id, row.RoundId, row.Phase, row.SubmittedAt, row.Score)).SingleOrDefaultAsync(ct);

    public async Task<IReadOnlyList<CandidateRow>> ListCandidatesAsync(Guid roundId, CancellationToken ct) =>
        await db.Candidates.AsNoTracking().Where(row => row.RoundId == roundId)
            .OrderByDescending(row => row.Score).ThenBy(row => row.SubmittedAt).ThenBy(row => row.ApplicationId)
            .Select(row => new CandidateRow(row.ApplicationId, row.StudentId, row.Score, row.SubmittedAt)).ToListAsync(ct);

    public async Task<AllocationRoundRow?> FindRoundAsync(Guid id, Guid? studentId, CancellationToken ct)
    {
        var row = await db.Rounds.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, ct);
        if (row is null)
        {
            return null;
        }

        var ledger = RoundStorage.Ledger(RoundStorage.Read(row));
        var offers = ledger.Offers.Where(offer => studentId is null || offer.Details.Student.Value == studentId)
            .Select(offer => new OfferRow(offer.Details.Id, offer.Details.Student.Value, offer.Details.Pool.Value,
                RoundStorage.OfferPhase(offer), offer.Details.Window.ExpiresAt)).ToArray();
        return new(row.Id, row.Phase, row.StartsOn, row.EndsBefore, ledger.Plan.OffersCloseAt, ledger.Plan.RequiredFee, offers);
    }

    public async Task<PlacementRow?> FindPlacementAsync(Guid id, CancellationToken ct) =>
        await (from right in db.Rights.AsNoTracking()
               where right.Id == id
               join stay in db.Stays.AsNoTracking() on right.Id equals stay.AllocationId into stays
               from stay in stays.DefaultIfEmpty()
               select new PlacementRow(right.Id, right.RoundId, right.StudentId, right.PoolCode, right.StartsOn,
                   right.EndsBefore, stay == null ? null : stay.BedCode, stay == null ? null : stay.PlacedAt))
            .SingleOrDefaultAsync(ct);

    public async Task<PaymentRow?> FindPaymentAsync(Guid id, CancellationToken ct) =>
        await db.Payments.AsNoTracking().Where(row => row.Id == id)
            .Select(row => new PaymentRow(row.Id, row.RoundId, row.OfferId, row.StudentId, row.Amount, row.ConfirmedAt))
            .SingleOrDefaultAsync(ct);
}
