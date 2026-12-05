using Housing.Contracts.Events;
using Housing.Data;
using Housing.EventProcessor;
using Housing.EventProcessor.Handlers;
using Housing.Events.ServiceBus;
using Microsoft.Extensions.Azure;

var builder = Host.CreateApplicationBuilder(args);
var configuration = builder.Configuration;
string consumer = configuration[$"{EventProcessorOptions.SectionName}:Consumer"] ?? "";
string sql = configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Set ConnectionStrings:DefaultConnection using user-secrets or environment variables.");
string serviceBus = configuration.GetConnectionString("ServiceBus")
    ?? throw new InvalidOperationException("Set ConnectionStrings:ServiceBus using user-secrets or environment variables.");

builder.Services.AddHousingData(sql);
builder.Services.AddAzureClients(azure => azure.AddServiceBusClient(serviceBus));
builder.Services.AddOptions<EventProcessorOptions>()
    .Bind(configuration.GetSection($"{EventProcessorOptions.SectionName}:{consumer}"))
    .ValidateDataAnnotations()
    .Validate(options => !string.IsNullOrWhiteSpace(options.TopicName) && !string.IsNullOrWhiteSpace(options.SubscriptionName),
        "TopicName and SubscriptionName are required.")
    .ValidateOnStart();

var listener = builder.Services.AddServiceBusEventListener();
switch (consumer)
{
    case "Allocation":
        listener.AddHandler<HousingCandidateQualifiedEvent, HousingCandidateQualifiedEventHandler>();
        break;
    case "Occupancy":
        listener.AddHandler<HousingAllocationsPublishedEvent, HousingAllocationsPublishedEventHandler>();
        break;
    default:
        throw new InvalidOperationException("Set EventProcessor:Consumer to Allocation or Occupancy.");
}

builder.Services.AddHostedService<SubscriptionWorker>();
await builder.Build().RunAsync();
