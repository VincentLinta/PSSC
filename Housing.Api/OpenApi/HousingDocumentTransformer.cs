using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Housing.Api.OpenApi;

internal sealed class HousingDocumentTransformer : IOpenApiDocumentTransformer
{
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken ct)
    {
        document.Info.Title = "PSSC Housing Allocation";
        document.Info.Version = "v1";
        document.Info.Description = "Local API for evaluating housing applications, allocating places, and assigning beds.";
        return Task.CompletedTask;
    }
}
