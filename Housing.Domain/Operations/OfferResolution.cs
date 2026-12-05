using System.Collections.Immutable;
using Housing.Domain.Errors;
using Housing.Domain.States;
using Housing.Functional;

namespace Housing.Domain.Operations;

/// <summary>Resolves offer decisions and releases capacity to eligible candidates.</summary>
public static class OfferResolution
{
    extension(HousingAllocationRound.OffersOpen state)
    {
        /// <summary>Applies an authorized decision only while the offer is eligible for it.</summary>
        public Result<HousingAllocationRound, WorkflowError> Resolve(Guid id, OfferDecision decision, DateTimeOffset now)
        {
            if (state.Ledger.Offers.FirstOrDefault(offer => offer.Details.Id == id) is not HousingOffer.Open open)
            {
                return new Result<HousingAllocationRound, WorkflowError>.Error(
                    new WorkflowError.Conflict("offerId", "No active offer is available for this decision."));
            }

            OfferDetails details = open.Details;
            var validations = decision switch
            {
                OfferDecision.Accept accept => Rules.Check(
                    (accept.StudentId == details.Student.Value, "offerId", "The offer is not yours."),
                    (details.Window.Contains(now), "expiresAt", "The offer is no longer active."),
                    (IsValidPayment(accept.Payment, state.Ledger.Plan, details, now), "paymentId",
                        "A matching confirmed payment for this offer and fee is required.")),
                OfferDecision.Decline decline => Rules.Check(
                    (decline.StudentId == details.Student.Value, "offerId", "The offer is not yours."),
                    (details.Window.Contains(now), "expiresAt", "The offer is no longer active.")),
                OfferDecision.Expire => Rules.Check(
                    (now >= details.Window.ExpiresAt, "expiresAt", "The offer has not yet expired.")),
                _ => throw new System.Diagnostics.UnreachableException(),
            };

            return validations.Map(_ =>
            {
                HousingOffer resolved = decision switch
                {
                    OfferDecision.Accept accept => new HousingOffer.Accepted(details, accept.Payment!.Id),
                    OfferDecision.Decline => new HousingOffer.Declined(details),
                    OfferDecision.Expire => new HousingOffer.Expired(details),
                    _ => throw new System.Diagnostics.UnreachableException(),
                };
                var offers = state.Ledger.Offers.Select(offer => offer == open ? resolved : offer).ToImmutableArray();
                return CloseIfSettled(new(OfferIssuing.Fill(state.Ledger with { Offers = offers }, now)));
            });
        }
    }

    internal static HousingAllocationRound CloseIfSettled(HousingAllocationRound.OffersOpen state) =>
        state.Ledger.Offers.Any(offer => offer is HousingOffer.Open)
            ? state : new HousingAllocationRound.DecisionsClosed(state.Ledger);

    private static bool IsValidPayment(PaymentConfirmation? payment, AllocationPlan plan, OfferDetails offer, DateTimeOffset now) =>
        payment is { } confirmation && confirmation.Id != Guid.Empty && confirmation.RoundId == plan.RoundId
        && confirmation.OfferId == offer.Id && confirmation.StudentId == offer.Student.Value
        && confirmation.Amount == plan.RequiredFee
        && confirmation.ConfirmedAt >= offer.Window.OpensAt && confirmation.ConfirmedAt <= now;
}
