using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Infrastructure.CorrelationId;
using Healthy.Shared.IntegrationEvents;
using Microsoft.Extensions.Configuration;

namespace Healthy.Shared.Infrastructure.Outbox;

/// <summary>
/// Écrit les messages d'outbox dans le même DbContext que les données métier, pour qu'ils soient validés dans une seule transaction.
/// Capture le contexte de trace courant afin que le processeur d'outbox poursuive la même trace lors de la publication.
/// L'exchange est lu dans <c>RabbitMQ:ExchangeName</c> (défaut <c>healthy.exchange</c>), comme le producteur de messages et le consommateur.
/// Point unique d'enrichissement de l'enveloppe v2 des événements (décision D7).
/// </summary>
public sealed class EfCoreOutboxWriter(
    IHasOutbox context,
    IConfiguration configuration,
    ICorrelationIdAccessor correlationIdAccessor,
    IEstablishmentContext establishmentContext) : IOutboxWriter
{
    private const string UnknownProducer = "Unknown";

    private readonly string _exchangeName = configuration["RabbitMQ:ExchangeName"] ?? "healthy.exchange";

    /// <summary>
    /// Complète l'enveloppe de l'événement puis l'ajoute à l'outbox : <c>Producer</c> (configuration <c>Messaging:Producer</c>, à défaut déduit de l'assembly d'entrée)
    /// et <c>EstablishmentId</c> (contexte d'établissement) seulement s'ils ne sont pas déjà renseignés, <c>CorrelationId</c> (si absent) et
    /// <c>DataClassification</c> (attribut <see cref="EventClassificationAttribute"/>, toujours). Sérialise avec <see cref="IntegrationEventJson.Options"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">Le type de l'événement ne porte pas <see cref="EventClassificationAttribute"/>.</exception>
    public Task EnqueueAsync<TEvent>(string routingKey, TEvent integrationEvent, CancellationToken cancellationToken = default)
        where TEvent : IntegrationEvent
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);

        var eventType = integrationEvent.GetType();
        var classification = eventType.GetCustomAttribute<EventClassificationAttribute>()
            ?? throw new InvalidOperationException(
                $"Integration event type '{eventType.FullName}' has no [EventClassification] attribute; every integration event must be classified.");

        var enriched = integrationEvent.WithEnvelope(
            string.IsNullOrWhiteSpace(integrationEvent.Producer) ? ResolveProducer() : integrationEvent.Producer,
            integrationEvent.CorrelationId ?? correlationIdAccessor.GetCorrelationId(),
            integrationEvent.EstablishmentId ?? establishmentContext.EstablishmentId,
            classification.Classification);

        var payloadJson = JsonSerializer.Serialize(enriched, eventType, IntegrationEventJson.Options);
        return EnqueueAsync(routingKey, eventType.FullName!, payloadJson, cancellationToken);
    }

    /// <summary>
    /// Ajoute une ligne d'outbox au DbContext, sans l'enregistrer, avec l'exchange configuré et le contexte de trace courant ; elle est persistée par le prochain <c>SaveChanges</c>.
    /// Variante à chaîne, <b>non exposée</b> par <see cref="IOutboxWriter"/> : réservée aux tests de l'outbox (<c>InternalsVisibleTo</c>).
    /// </summary>
    internal Task EnqueueAsync(string routingKey, string eventTypeName, string payloadJson, CancellationToken cancellationToken = default)
    {
        var activity = Activity.Current;
        var message = new OutboxMessage
        {
            Id = Guid.NewGuid(),
            Exchange = _exchangeName,
            RoutingKey = routingKey,
            EventTypeName = eventTypeName,
            PayloadJson = payloadJson,
            CreatedAtUtc = DateTime.UtcNow,
            TraceParent = activity?.Id,
            TraceState = activity?.TraceStateString
        };
        context.OutboxMessages.Add(message);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Nom du service producteur déduit du nom de l'assembly d'entrée : sans le préfixe <c>Healthy.</c> ni le suffixe <c>.Api</c>
    /// (<c>Healthy.Patient.Api</c> donne <c>Patient</c>) ; <c>Unknown</c> si le nom est absent ou vide.
    /// </summary>
    /// <param name="assemblyName">Nom de l'assembly d'entrée.</param>
    internal static string DefaultProducerName(string? assemblyName)
    {
        if (string.IsNullOrWhiteSpace(assemblyName))
            return UnknownProducer;

        var name = assemblyName.Trim();
        if (name.StartsWith("Healthy.", StringComparison.Ordinal))
            name = name["Healthy.".Length..];
        if (name.EndsWith(".Api", StringComparison.Ordinal))
            name = name[..^".Api".Length];
        return name.Length == 0 ? UnknownProducer : name;
    }

    private string ResolveProducer()
    {
        var configured = configuration["Messaging:Producer"];
        return string.IsNullOrWhiteSpace(configured)
            ? DefaultProducerName(Assembly.GetEntryAssembly()?.GetName().Name)
            : configured.Trim();
    }
}
