using System.Text.Json;

namespace PadForge.Engine.Hiding;

/// <summary>Abstraction over HidHide state for testability.</summary>
public interface IHidHideStore
{
    bool IsAvailable { get; }
    IReadOnlyList<string> GetBlacklist();
    void SetBlacklist(IEnumerable<string> ids);
    IReadOnlyList<string> GetWhitelist();
    void SetWhitelist(IEnumerable<string> paths);
    bool GetActive();
    void SetActive(bool active);
}

public sealed class HidHideStore : IHidHideStore
{
    private readonly HidHideClient _client = new();

    public bool IsAvailable => HidHideClient.IsInstalled();
    public IReadOnlyList<string> GetBlacklist() => _client.GetBlacklist();
    public void SetBlacklist(IEnumerable<string> ids) => _client.SetBlacklist(ids);
    public IReadOnlyList<string> GetWhitelist() => _client.GetWhitelist();
    public void SetWhitelist(IEnumerable<string> paths) => _client.SetWhitelist(paths);
    public bool GetActive() => _client.GetActive();
    public void SetActive(bool active) => _client.SetActive(active);
}

/// <summary>
/// Hides physical devices from games via HidHide, whitelisting PadForge itself.
/// Every change is journaled to disk first, so a crash never leaves controllers "vanished":
/// <see cref="RestoreAll"/> (called on start-up and shutdown) reverts exactly what PadForge added.
/// </summary>
public sealed class DeviceHider
{
    private readonly IHidHideStore _store;
    private readonly string _journalPath;
    private readonly string _selfImagePath;
    private readonly Lock _lock = new();

    public DeviceHider(IHidHideStore store, string journalPath, string selfImagePath)
    {
        _store = store;
        _journalPath = journalPath;
        _selfImagePath = selfImagePath;
    }

    public bool IsAvailable => _store.IsAvailable;

    public IReadOnlyList<string> HiddenByUs
    {
        get
        {
            lock (_lock) return LoadJournal().Blacklisted;
        }
    }

    public void Hide(string instanceId)
    {
        lock (_lock)
        {
            var journal = LoadJournal();

            var whitelist = _store.GetWhitelist();
            if (!whitelist.Contains(_selfImagePath, StringComparer.OrdinalIgnoreCase))
            {
                journal.Whitelisted.Add(_selfImagePath);
                SaveJournal(journal);
                _store.SetWhitelist([.. whitelist, _selfImagePath]);
            }

            var blacklist = _store.GetBlacklist();
            if (!blacklist.Contains(instanceId, StringComparer.OrdinalIgnoreCase))
            {
                journal.Blacklisted.Add(instanceId);
                SaveJournal(journal);
                _store.SetBlacklist([.. blacklist, instanceId]);
            }

            if (!_store.GetActive())
            {
                journal.ActivatedHiding = true;
                SaveJournal(journal);
                _store.SetActive(true);
            }
        }
    }

    /// <summary>Unhides a device only if PadForge hid it.</summary>
    public void Unhide(string instanceId)
    {
        lock (_lock)
        {
            var journal = LoadJournal();
            var ours = journal.Blacklisted.FirstOrDefault(i => string.Equals(i, instanceId, StringComparison.OrdinalIgnoreCase));
            if (ours is null) return;

            _store.SetBlacklist(_store.GetBlacklist().Where(i => !string.Equals(i, instanceId, StringComparison.OrdinalIgnoreCase)));
            journal.Blacklisted.Remove(ours);
            SaveJournal(journal);
        }
    }

    /// <summary>Reverts every change PadForge made (blacklist entries, whitelist entry, active flag).</summary>
    public void RestoreAll()
    {
        lock (_lock)
        {
            var journal = LoadJournal();
            if (journal.IsEmpty) return;

            if (journal.Blacklisted.Count > 0)
            {
                var remove = new HashSet<string>(journal.Blacklisted, StringComparer.OrdinalIgnoreCase);
                _store.SetBlacklist(_store.GetBlacklist().Where(i => !remove.Contains(i)));
            }
            if (journal.Whitelisted.Count > 0)
            {
                var remove = new HashSet<string>(journal.Whitelisted, StringComparer.OrdinalIgnoreCase);
                _store.SetWhitelist(_store.GetWhitelist().Where(p => !remove.Contains(p)));
            }
            if (journal.ActivatedHiding) _store.SetActive(false);

            File.Delete(_journalPath);
        }
    }

    private Journal LoadJournal()
    {
        if (!File.Exists(_journalPath)) return new Journal();
        try
        {
            return JsonSerializer.Deserialize<Journal>(File.ReadAllText(_journalPath)) ?? new Journal();
        }
        catch (JsonException)
        {
            return new Journal();
        }
    }

    private void SaveJournal(Journal journal)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_journalPath)!);
        var tmp = _journalPath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(journal));
        File.Move(tmp, _journalPath, overwrite: true);
    }

    private sealed class Journal
    {
        public List<string> Blacklisted { get; set; } = [];
        public List<string> Whitelisted { get; set; } = [];
        public bool ActivatedHiding { get; set; }

        public bool IsEmpty => Blacklisted.Count == 0 && Whitelisted.Count == 0 && !ActivatedHiding;
    }
}

public static class DeviceInstanceId
{
    /// <summary>
    /// Converts a device interface path to its device instance id:
    /// <c>\\?\hid#vid_054c&amp;pid_09cc#7&amp;2a&amp;0&amp;0000#{4d1e55b2-...}</c> → <c>HID\VID_054C&amp;PID_09CC\7&amp;2A&amp;0&amp;0000</c>.
    /// </summary>
    public static string? FromInterfacePath(string? interfacePath)
    {
        if (string.IsNullOrEmpty(interfacePath)) return null;
        var p = interfacePath;
        foreach (var prefix in new[] { @"\\?\", @"\??\", @"\\.\" })
        {
            if (p.StartsWith(prefix, StringComparison.Ordinal))
            {
                p = p[prefix.Length..];
                break;
            }
        }
        var guidStart = p.LastIndexOf("#{", StringComparison.Ordinal);
        if (guidStart > 0) p = p[..guidStart];
        var parts = p.Split('#');
        return parts.Length < 3 ? null : string.Join('\\', parts).ToUpperInvariant();
    }
}
