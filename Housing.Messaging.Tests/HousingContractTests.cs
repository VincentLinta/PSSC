using System.Net.Mime;
using System.Text.Json;
using Azure.Messaging.ServiceBus;
using CloudNative.CloudEvents;
using CloudNative.CloudEvents.SystemTextJson;
using Housing.Api.Mapping;
using Housing.Contracts.Events;
using Housing.Data.Repositories;
using Housing.Domain.Events;
using Housing.Domain.States;
using Housing.Domain.ValueObjects;
using Housing.EventProcessor.Handlers;
using Housing.Events;
using Housing.Events.ServiceBus;
using Housing.Functional;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Housing.Messaging.Tests;

/// <summary>Exercises the public contracts and transport behavior without a running broker.</summary>
public sealed class HousingContractTests
{
    /// <summary>Routes both structured CloudEvents to their consuming handlers and tolerates redelivery.</summary>
    [Fact]
    public async Task SendAsync_QualifiedCandidateAndFinalizedRound_RouteToDistinctProjections()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var imports = new Imports();
        await using var services = CreateServices(imports);
        var dispatchers = services.GetServices<IEventDispatcher>().ToDictionary(dispatcher => dispatcher.EventType);
        var client = new RecordingClient();
        await using var sender = new ServiceBusTopicEventSender(client, TimeProvider.System,
            Options.Create(new ServiceBusEventsOptions()), NullLogger<ServiceBusTopicEventSender>.Instance);
        Guid round = Guid.NewGuid();
        Guid application = Guid.NewGuid();
        var student = Value(StudentId.Create(Guid.NewGuid()));
        var score = Value(HousingScore.Create(82.57m));
        var pool = Value(DormitoryPoolId.Parse("A"));
        var term = Value(HousingPeriod.Create(new(2026, 9, 1), new(2026, 10, 1)));
        var qualified = new HousingApplicationQualifiedEvent(application, round, student, score,
            new(2026, 8, 24, 10, 0, 0, TimeSpan.Zero), [pool]);
        var finalized = new HousingAllocationRoundFinalizedEvent(round, [new(application, round, student, pool, term)],
            new Dictionary<string, int> { ["A"] = 0 });

        await sender.SendAsync(new("qualified"), qualified.ToIntegrationEvent(), ct);
        await sender.SendAsync(new("allocations"), finalized.ToIntegrationEvent(), ct);
        CloudEvent candidate = Decode(Assert.Single(client.Topics["qualified"].Messages));
        CloudEvent allocations = Decode(Assert.Single(client.Topics["allocations"].Messages));
        Assert.NotEqual(candidate.Type, allocations.Type);
        Assert.Equal(EventProcessingResult.Completed, await dispatchers[candidate.Type!].DispatchAsync(candidate.Data, ct));
        Assert.Equal(EventProcessingResult.Completed, await dispatchers[candidate.Type!].DispatchAsync(candidate.Data, ct));
        Assert.Equal(EventProcessingResult.Completed, await dispatchers[allocations.Type!].DispatchAsync(allocations.Data, ct));
        Assert.Equal(EventProcessingResult.Completed, await dispatchers[allocations.Type!].DispatchAsync(allocations.Data, ct));

        QualifiedCandidate delivered = Assert.Single(imports.Candidates.Values);
        Assert.Equal(qualified.Score, delivered.Score);
        Assert.Equal(qualified.SubmittedAt, delivered.SubmittedAt);
        Assert.Equal(pool, Assert.Single(delivered.Preferences.Pools));
        Assert.Equal(Assert.Single(finalized.Allocations), Assert.Single(imports.Rights.Values));
    }

    /// <summary>Rejects broken data before calling a consumer and never inserts a candidate after freeze.</summary>
    [Fact]
    public async Task DispatchAsync_InvalidOrLateCandidate_ReturnsFailedWithoutRegisteringCandidate()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var imports = new Imports { Frozen = true };
        await using var services = CreateServices(imports);
        var dispatcher = services.GetServices<IEventDispatcher>()
            .Single(candidate => candidate.EventType == HousingCandidateQualifiedEvent.EventType);
        var contract = new HousingCandidateQualifiedEvent(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            85m, new(2026, 9, 1, 10, 0, 0, TimeSpan.Zero), ["A"]);
        var missingProperties = JsonSerializer.SerializeToElement(new { applicationId = contract.ApplicationId });
        Assert.Equal(EventProcessingResult.Failed, await dispatcher.DispatchAsync(missingProperties, ct));
        Assert.Equal(0, imports.Attempts);
        Assert.Equal(EventProcessingResult.Failed, await dispatcher.DispatchAsync(
            JsonSerializer.SerializeToElement(contract, JsonSerializerOptions.Web), ct));
        Assert.Equal(1, imports.Attempts);
        Assert.Empty(imports.Candidates);
    }

    private static ServiceProvider CreateServices(Imports imports)
    {
        var services = new ServiceCollection().AddLogging().AddSingleton<IHousingImports>(imports);
        services.AddServiceBusEventListener()
            .AddHandler<HousingCandidateQualifiedEvent, HousingCandidateQualifiedEventHandler>()
            .AddHandler<HousingAllocationsPublishedEvent, HousingAllocationsPublishedEventHandler>();
        return services.BuildServiceProvider();
    }

    private static CloudEvent Decode(ServiceBusMessage message)
    {
        var contentType = new ContentType(message.ContentType);
        Assert.Equal("application/cloudevents+json", contentType.MediaType);
        CloudEvent envelope = new JsonEventFormatter().DecodeStructuredModeMessage(
            message.Body.ToMemory(), contentType, extensionAttributes: null);
        Assert.Equal(envelope.Id, message.MessageId);
        Assert.Equal(envelope.Type, message.Subject);
        return envelope;
    }

    private static T Value<T, TError>(Result<T, TError> result) =>
        Assert.IsType<Result<T, TError>.Ok>(result).Value;

    private sealed class RecordingClient : ServiceBusClient
    {
        internal Dictionary<string, RecordingSender> Topics { get; } = new(StringComparer.Ordinal);

        public override ServiceBusSender CreateSender(string queueOrTopicName)
        {
            var sender = new RecordingSender();
            Topics.Add(queueOrTopicName, sender);
            return sender;
        }
    }

    private sealed class RecordingSender : ServiceBusSender
    {
        internal List<ServiceBusMessage> Messages { get; } = [];

        public override Task SendMessageAsync(ServiceBusMessage message, CancellationToken cancellationToken = default)
        {
            Messages.Add(message);
            return Task.CompletedTask;
        }

        public override ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class Imports : IHousingImports
    {
        internal Dictionary<Guid, QualifiedCandidate> Candidates { get; } = [];
        internal Dictionary<Guid, HousingRight> Rights { get; } = [];
        internal bool Frozen { get; init; }
        internal int Attempts { get; private set; }

        public Task<CandidateImport> RegisterCandidateAsync(QualifiedCandidate candidate, CancellationToken ct)
        {
            Attempts++;
            return Task.FromResult(Frozen ? CandidateImport.Frozen
                : Candidates.TryAdd(candidate.ApplicationId, candidate) ? CandidateImport.Registered : CandidateImport.Duplicate);
        }

        public Task<bool> RegisterRightsAsync(IReadOnlyList<HousingRight> rights, CancellationToken ct)
        {
            foreach (var right in rights)
            {
                if (!Rights.TryAdd(right.Id, right) && Rights[right.Id] != right)
                {
                    return Task.FromResult(false);
                }
            }

            return Task.FromResult(true);
        }
    }
}
