using System.Data;
using Housing.Data.Entities;
using Housing.Domain.Errors;
using Housing.Domain.Repositories;
using Housing.Domain.States;
using Housing.Domain.ValueObjects;
using Housing.Functional;
using Microsoft.EntityFrameworkCore;

namespace Housing.Data.Repositories;

internal sealed class StaysRepository(HousingContext db) : IStaysRepository
{
    public async Task<PlacementAvailability> LoadAsync(Guid allocationId, CancellationToken ct)
    {
        var row = await db.Rights.AsNoTracking().SingleOrDefaultAsync(right => right.Id == allocationId, ct);
        if (row is null)
        {
            return new(null, null, new HashSet<BedId>());
        }

        var right = Storage.ReadRight(row);
        var stay = await db.Stays.AsNoTracking().SingleOrDefaultAsync(stay => stay.AllocationId == allocationId, ct);
        var bedCodes = await Overlapping(right).Select(stay => stay.BedCode).Distinct().ToListAsync(ct);
        return new(right, stay is null ? null : ReadStay(stay, right),
            bedCodes.Select(code => Storage.Value(BedId.Parse(code))).ToHashSet());
    }

    public async Task<Result<Unit, WorkflowError>> SaveAsync(DormStay.Occupied stay, CancellationToken ct)
    {
        // The range check and replacement must commit together, including for different students.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var existing = await db.Stays.FindAsync([stay.Right.Id], ct);
        if ((existing?.Revision ?? 0) != stay.Revision - 1
            || existing?.BedCode != stay.Transfer?.ReleasedBed.Value)
        {
            return Conflict("allocationId", "The existing stay changed. Reload the assignment and retry.");
        }

        if (await Overlapping(stay.Right).AnyAsync(row => row.BedCode == stay.Bed.Id.Value, ct))
        {
            return Conflict("bedCode", "The bed is no longer available for that period.");
        }

        var row = existing ?? db.Stays.Add(new DormStayEntity
        {
            AllocationId = stay.Right.Id,
            BedCode = stay.Bed.Id.Value,
            Room = stay.Bed.Room,
            StartsOn = stay.Right.Period.StartsOn,
            EndsBefore = stay.Right.Period.EndsBefore,
        }).Entity;
        row.BedCode = stay.Bed.Id.Value;
        row.Room = stay.Bed.Room;
        row.HandoverReceiptId = stay.Handover.Value;
        row.ReleasedBedCode = stay.Transfer?.ReleasedBed.Value;
        row.ReleaseReceiptId = stay.Transfer?.Release.Value;
        row.PlacedAt = stay.PlacedAt;
        row.Revision = stay.Revision;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new Result<Unit, WorkflowError>.Ok(default);
    }

    private IQueryable<DormStayEntity> Overlapping(HousingRight right) =>
        db.Stays.AsNoTracking().Where(stay => stay.StartsOn < right.Period.EndsBefore
            && right.Period.StartsOn < stay.EndsBefore);

    private static DormStay.Occupied ReadStay(DormStayEntity row, HousingRight right)
    {
        TransferReceipt? transfer = (row.ReleasedBedCode, row.ReleaseReceiptId) switch
        {
            (null, null) => null,
            ({ } bed, { } receipt) => new(Storage.Value(BedId.Parse(bed)), Storage.Value(HandoverReceiptId.Create(receipt))),
            _ => throw Storage.Invalid(nameof(DormStayEntity.ReleaseReceiptId)),
        };
        return new(right, new(Storage.Value(BedId.Parse(row.BedCode)), row.Room, right.Pool), row.PlacedAt,
            Storage.Value(HandoverReceiptId.Create(row.HandoverReceiptId)), transfer, row.Revision);
    }

    private static Result<Unit, WorkflowError> Conflict(string code, string message) =>
        new Result<Unit, WorkflowError>.Error(new WorkflowError.Conflict(code, message));
}
