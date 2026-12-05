using Housing.Api.Authentication;
using Housing.Api.Mapping;
using Housing.Api.Models;
using Housing.Data.Queries;
using Housing.Data.Repositories;
using Housing.Domain.States;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Housing.Api.Endpoints;

internal static class PaymentEndpoints
{
    internal static void MapPayments(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/housing/payments/{id:guid}").WithTags("Local payment adapter")
            .RequireAuthorization(policy => policy.RequireRole(LocalRoles.PaymentSystem));
        group.MapPost("/", RecordAsync).WithName("RecordPaymentConfirmation").WithSummary("Register a verified payment")
            .WithDescription("The trusted local payment adapter attests to a RON payment for a specific offer.");
        group.MapGet("/", GetAsync).WithName("GetPaymentConfirmation").WithSummary("Read a payment attestation")
            .WithDescription("Returns only attestations recorded by the local payment adapter.");
    }

    private static async Task<Results<Created<PaymentConfirmationResponse>, ValidationProblem>> RecordAsync(Guid id,
        RecordPaymentConfirmationRequest request, IPaymentConfirmations payments, TimeProvider clock, CancellationToken ct)
    {
        var result = await payments.RecordAsync(new PaymentConfirmation(id, request.RoundId.GetValueOrDefault(),
            request.OfferId.GetValueOrDefault(), request.StudentId.GetValueOrDefault(),
            request.Amount.GetValueOrDefault(), clock.GetUtcNow()), ct);
        return result.Match<Results<Created<PaymentConfirmationResponse>, ValidationProblem>>(payment => TypedResults.Created(
            $"/housing/payments/{payment.Id:D}", new PaymentConfirmationResponse(
                payment.Id, payment.RoundId, payment.OfferId, payment.StudentId, payment.Amount, payment.ConfirmedAt)),
            error => error.ToValidationProblem());
    }

    private static async Task<Results<Ok<PaymentConfirmationResponse>, NotFound>> GetAsync(
        Guid id, IHousingQueries queries, CancellationToken ct)
    {
        var row = await queries.FindPaymentAsync(id, ct);
        return row is null ? TypedResults.NotFound() : TypedResults.Ok(new PaymentConfirmationResponse(
            row.Id, row.RoundId, row.OfferId, row.StudentId, row.Amount, row.ConfirmedAt));
    }
}
