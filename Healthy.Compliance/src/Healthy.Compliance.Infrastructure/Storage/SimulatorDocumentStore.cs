using System.Collections.Concurrent;
using Healthy.Compliance.Application.Ports;

namespace Healthy.Compliance.Infrastructure.Storage;

/// <summary>
/// Simulateur en mémoire de <see cref="IDocumentStore"/> (<c>DocumentStore:Provider</c> = <c>Simulator</c>) : développement sans stockage objet et tests.
/// Les liens émis (<c>http://document-store.simulator/&lt;clé&gt;?expires=…</c>) ne sont pas lisibles : ils servent à vérifier la durée et la clé.
/// </summary>
public sealed class SimulatorDocumentStore(TimeProvider clock) : IDocumentStore
{
    private readonly ConcurrentDictionary<string, StoredObject> _objects = new(StringComparer.Ordinal);

    /// <summary>Contenu et type d'un objet stocké.</summary>
    public sealed record StoredObject(byte[] Content, string ContentType);

    /// <summary>Nombre d'objets stockés.</summary>
    public int Count => _objects.Count;

    /// <summary>Indique si une clé est stockée.</summary>
    public bool Contains(string objectKey) => _objects.ContainsKey(objectKey);

    /// <summary>Clés stockées.</summary>
    public IReadOnlyCollection<string> Keys => _objects.Keys.ToList();

    public async Task PutAsync(string objectKey, Stream content, string contentType, CancellationToken cancellationToken = default)
    {
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        _objects[objectKey] = new StoredObject(buffer.ToArray(), contentType);
    }

    public Task<DocumentReadLink> GetReadUrlAsync(string objectKey, TimeSpan lifetime, CancellationToken cancellationToken = default)
    {
        if (!_objects.ContainsKey(objectKey))
            throw new FileNotFoundException($"The object '{objectKey}' does not exist in the simulator.");

        var expiresAt = clock.GetUtcNow().UtcDateTime.Add(lifetime);
        return Task.FromResult(new DocumentReadLink($"http://document-store.simulator/{objectKey}?expires={new DateTimeOffset(expiresAt).ToUnixTimeSeconds()}", expiresAt));
    }

    public Task DeleteAsync(string objectKey, CancellationToken cancellationToken = default)
    {
        _objects.TryRemove(objectKey, out _);
        return Task.CompletedTask;
    }
}
