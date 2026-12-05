using System.Collections.Immutable;
using Housing.Domain.Errors;
using Housing.Domain.States;
using Housing.Domain.ValueObjects;
using Housing.Functional;

namespace Housing.Domain.Operations;

/// <summary>Validates a new allocation round.</summary>
public static class AllocationValidation
{
    extension(HousingAllocationRound.Unvalidated state)
    {
        /// <summary>Validates the calendar, fee, and individual pool quotas.</summary>
        public Result<HousingAllocationRound.Validated, WorkflowError> Validate(
            IReadOnlyList<QualifiedCandidate> candidates, HousingInventory inventory, DateTimeOffset now)
        {
            var command = state.Command;
            var period = HousingPeriod.Create(command.StartsOn, command.EndsBefore);
            var quotas = ImmutableArray.CreateBuilder<PoolQuota>();
            var seen = new HashSet<DormitoryPoolId>();
            bool validQuotas = command.Quotas is { Count: > 0 and <= 20 };
            foreach (var quota in command.Quotas ?? [])
            {
                if (quota is null
                    || DormitoryPoolId.Parse(quota.PoolCode) is not Result<DormitoryPoolId, DormitoryPoolIdError>.Ok pool
                    || PoolCapacity.Create(quota.Capacity) is not Result<PoolCapacity, PoolCapacityError>.Ok capacity
                    || !seen.Add(pool.Value)
                    || inventory.Beds.Count(bed => bed.Pool == pool.Value) < capacity.Value.Value)
                {
                    validQuotas = false;
                }
                else
                {
                    quotas.Add(new(pool.Value, capacity.Value));
                }
            }

            return Rules.Check(
                (command.RoundId != Guid.Empty, "roundId", "A round ID is required."),
                (period is Result<HousingPeriod, HousingPeriodError>.Ok
                    && command.EndsBefore > DateOnly.FromDateTime(now.UtcDateTime),
                    "period", "The future or current term must span 1 to 366 days."),
                (command.OffersCloseAt > now && command.OffersCloseAt - now <= TimeSpan.FromDays(90)
                    && DateOnly.FromDateTime(command.OffersCloseAt.UtcDateTime) < command.EndsBefore,
                    "offersCloseAt", "Offers must close within 90 days and before the end of the term."),
                (command.OfferLifetimeMinutes is >= 1 and <= 10080,
                    "offerLifetimeMinutes", "Offer lifetime must be between 1 and 10080 minutes."),
                (command.RequiredFee is > 0 and <= 100_000 && decimal.Round(command.RequiredFee, 2) == command.RequiredFee,
                    "requiredFee", "Provide a positive RON fee with at most two decimal places (max 100000)."),
                (validQuotas, "quotas", "Provide distinct pools with positive quotas within their bed capacity."))
                .Map(_ => new HousingAllocationRound.Validated(
                    new(command.RoundId, period.GetValueOrThrow(_ => new InvalidOperationException("Validated period was lost.")),
                        command.OffersCloseAt, TimeSpan.FromMinutes(command.OfferLifetimeMinutes), command.RequiredFee,
                        quotas.ToImmutable()), candidates.ToImmutableArray()));
        }
    }
}
