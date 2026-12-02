namespace PadForge.Engine.Runtime;

/// <summary>Aggregates input providers and dispatches <see cref="IInputProvider.Open"/> by id prefix.</summary>
public sealed class InputRegistry(IEnumerable<IInputProvider> providers) : IDisposable
{
    private readonly IInputProvider[] _providers = providers.ToArray();

    /// <summary>The registered provider of type <typeparamref name="T"/>, if any.</summary>
    public T? Find<T>() where T : class, IInputProvider => _providers.OfType<T>().FirstOrDefault();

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
