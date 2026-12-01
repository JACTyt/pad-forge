namespace PadForge.Engine.Runtime;

/// <summary>Aggregates input providers and dispatches <see cref="IInputProvider.Open"/> by id prefix.</summary>
public sealed class InputRegistry(IEnumerable<IInputProvider> providers) : IDisposable
{
    private readonly IInputProvider[] _providers = providers.ToArray();

    public IReadOnlyList<InputDeviceInfo> Enumerate() => _providers.SelectMany(p => p.Enumerate()).ToList();

    public IInputDevice? Open(string id)
    {
        foreach (var p in _providers)
        {
            if (id.StartsWith(p.Api + ":", StringComparison.Ordinal)) return p.Open(id);
        }
        return null;
    }

    public void Dispose()
    {
        foreach (var p in _providers) p.Dispose();
    }
}
