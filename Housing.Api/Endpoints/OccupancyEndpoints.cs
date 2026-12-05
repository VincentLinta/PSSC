using Housing.Api.Authentication;
using Housing.Api.Mapping;
using Housing.Api.Models;
using Housing.Data.Queries;
using Housing.Domain.Commands;
using Housing.Domain.Workflows;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Housing.Api.Endpoints;

internal static class OccupancyEndpoints
{
    internal static void MapOccupancy(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/housing/stays/{id:guid}").WithTags("Housing and occupancy")
            .RequireAuthorization(policy => policy.RequireRole(LocalRoles.Administrator));
        group.MapGet("/", GetAsync).WithName("GetDormStay").WithSummary("Read the housing right and assigned bed")
            .WithDescription("Returns a right delivered to the occupancy context, with the current bed if placed.");
        group.MapPatch("/", PlaceAsync).WithName("PlaceResident").WithSummary("Record an arrival or transfer")
            .WithDescription("Assigns a compatible bed and releases the previous one atomically on transfer.");
    }

    private static async Task<Results<Ok<HousingPlacementResponse>, NotFound>> GetAsync(
        Guid id, IHousingQueries queries, CancellationToken ct)
    {
        var row = await queries.FindPlacementAsync(id, ct);
        return row is null ? TypedResults.NotFound() : TypedResults.Ok(new HousingPlacementResponse(
            row.AllocationId, row.RoundId, row.StudentId, row.PoolCode, row.StartsOn, row.EndsBefore, row.BedCode, row.PlacedAt));
    }

    private static async Task<Results<Ok<ResidentPlacedResponse>, ValidationProblem>> PlaceAsync(Guid id,
        PlaceResidentRequest request, PlaceResidentWorkflow workflow, CancellationToken ct)
    {
        var result = await workflow.ExecuteAsync(new PlaceResidentCommand(id, request.IsTransfer, request.BedCode,
            request.HandoverReceiptId, request.ReleaseReceiptId), ct);
        return result.Match<Results<Ok<ResidentPlacedResponse>, ValidationProblem>>(
            placed => TypedResults.Ok(new ResidentPlacedResponse(placed.AllocationId, placed.Bed.Value,
                placed.ReleasedBed?.Value, placed.PlacedAt)), error => error.ToValidationProblem());
    }
}
