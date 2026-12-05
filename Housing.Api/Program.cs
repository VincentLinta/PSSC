using System.Text.Json.Serialization;
using Housing.Api.Authentication;
using Housing.Api.Configuration;
using Housing.Api.Endpoints;
using Housing.Api.Messaging;
using Housing.Api.Middleware;
using Housing.Api.OpenApi;
using Housing.Data;
using Housing.Domain.States;
using Housing.Domain.Workflows;
using Housing.Events.ServiceBus;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Azure;
using Microsoft.Extensions.Options;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
if (!builder.Environment.IsDevelopment())
{
    throw new InvalidOperationException("The local lab API requires the Development environment and loopback access.");
}

var configuration = builder.Configuration;
string sql = configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Set ConnectionStrings:DefaultConnection using user-secrets or environment variables.");
string serviceBus = configuration.GetConnectionString("ServiceBus")
    ?? throw new InvalidOperationException("Set ConnectionStrings:ServiceBus using user-secrets or environment variables.");

builder.Services.AddHousingData(sql);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<QualifyHousingApplicationWorkflow>();
builder.Services.AddScoped<AllocateHousingPlacesWorkflow>();
builder.Services.AddScoped<PlaceResidentWorkflow>();
builder.Services.AddOptions<HousingOptions>().Bind(configuration.GetSection(HousingOptions.SectionName))
    .ValidateDataAnnotations()
    .Validate(options => options.IsValid(), "Check admission dates, scoring limits, and unique bed codes.")
    .ValidateOnStart();
builder.Services.AddSingleton(provider => provider.GetRequiredService<IOptions<HousingOptions>>().Value.Inventory());
builder.Services.AddSingleton(provider => provider.GetRequiredService<IOptions<HousingOptions>>().Value
    .Rules(provider.GetRequiredService<HousingInventory>()));
builder.Services.AddOptions<MessagingOptions>().Bind(configuration.GetSection(MessagingOptions.SectionName))
    .ValidateDataAnnotations()
    .Validate(options => !string.IsNullOrWhiteSpace(options.QualifiedTopic) && !string.IsNullOrWhiteSpace(options.AllocationsTopic)
        && !string.Equals(options.QualifiedTopic, options.AllocationsTopic, StringComparison.OrdinalIgnoreCase),
        "Two distinct housing topics are required.")
    .ValidateOnStart();
builder.Services.AddAzureClients(azure => azure.AddServiceBusClient(serviceBus).ConfigureOptions(options =>
{
    options.RetryOptions.TryTimeout = TimeSpan.FromSeconds(5);
    options.RetryOptions.MaxRetries = 1;
}));
builder.Services.AddServiceBusEventSender(configuration);

builder.Services.AddOptions<LocalAccessOptions>().Bind(configuration.GetSection(LocalAccessOptions.SectionName))
    .ValidateDataAnnotations()
    .Validate(options => options.IsValid(), "Supply unique local tokens of at least 32 characters and valid roles/IDs.")
    .ValidateOnStart();
builder.Services.AddAuthentication(LocalTokenHandler.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, LocalTokenHandler>(LocalTokenHandler.SchemeName, _ => { });
builder.Services.AddAuthorization();
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
builder.Services.ConfigureHttpJsonOptions(options =>
{
    var json = options.SerializerOptions;
    json.RespectNullableAnnotations = true;
    json.RespectRequiredConstructorParameters = true;
    json.NumberHandling = JsonNumberHandling.Strict;
    json.PropertyNameCaseInsensitive = false;
    json.AllowDuplicateProperties = false;
    json.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    json.Converters.Add(new JsonStringEnumConverter());
});
builder.Services.AddExceptionHandler<HousingConcurrencyHandler>();
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails =
    context => context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier);
builder.Services.AddOpenApi(options => options.AddDocumentTransformer<HousingDocumentTransformer>());

var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();
app.MapOpenApi();
app.MapScalarApiReference();
app.MapApplications();
app.MapAllocationRounds();
app.MapOccupancy();
app.MapPayments();
await app.RunAsync();
