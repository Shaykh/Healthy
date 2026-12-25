using Healthy.Mobile.Core.Appointments;

namespace Healthy.Mobile.Core.Tests.Appointments;

/// <summary>Stockage chiffré en mémoire ; une écriture peut être suspendue et la lecture ou l'écriture peuvent échouer.</summary>
internal sealed class InMemorySecureStore : ISecureValueStore
{
    public string? Value { get; private set; }

    public TaskCompletionSource? WriteGate { get; set; }

    public Exception? ReadFailure { get; set; }

    public Exception? WriteFailure { get; set; }

    public Task<string?> GetAsync() => ReadFailure is null ? Task.FromResult(Value) : Task.FromException<string?>(ReadFailure);

    public async Task SetAsync(string value)
    {
        if (WriteGate is { } gate)
        {
            await gate.Task;
        }

        if (WriteFailure is not null)
        {
            throw WriteFailure;
        }

        Value = value;
    }

    public void Remove() => Value = null;
}
