namespace PadForge.Core.Profiles;

public sealed record ProfileLoadResult(string Path, Profile? Profile, string? Error);

/// <summary>One JSON file per profile in a directory.</summary>
public sealed class ProfileStore(string directory)
{
    public string Directory { get; } = directory;

    public IReadOnlyList<ProfileLoadResult> LoadAll()
    {
        if (!System.IO.Directory.Exists(Directory)) return [];
        return System.IO.Directory.EnumerateFiles(Directory, "*.json")
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .Select(Load)
            .ToList();
    }

    public static ProfileLoadResult Load(string path)
    {
        try
        {
            return new ProfileLoadResult(path, ProfileSerializer.Deserialize(File.ReadAllText(path)), null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                       or System.Text.Json.JsonException or ProfileValidationException)
        {
            return new ProfileLoadResult(path, null, ex.Message);
        }
    }

    /// <summary>Validates and writes atomically. Returns the file path.</summary>
    public string Save(Profile profile, string? fileName = null)
    {
        var errors = ProfileSerializer.Validate(profile);
        if (errors.Count > 0) throw new ProfileValidationException(errors);

        System.IO.Directory.CreateDirectory(Directory);
        var path = Path.Combine(Directory, fileName ?? ToFileName(profile.Name));
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, ProfileSerializer.Serialize(profile));
        File.Move(tmp, path, overwrite: true);
        return path;
    }

    public static string ToFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var clean = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim();
        return (clean.Length == 0 ? "profile" : clean) + ".json";
    }
}
