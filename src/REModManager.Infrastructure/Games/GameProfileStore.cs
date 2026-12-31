using REModManager.Core.Common;
using REModManager.Core.Games;
using REModManager.Infrastructure.Storage;

namespace REModManager.Infrastructure.Games;

public sealed record ProfileLoadResult(IReadOnlyList<GameProfile> Profiles, IReadOnlyList<string> Errors);

/// <summary>Built-in profiles plus the JSON files in the data folder, which override by id.</summary>
public sealed class GameProfileStore(DataPaths paths)
{
    public ProfileLoadResult Load()
    {
        var profiles = new Dictionary<string, GameProfile>();
        var errors = new List<string>();
        foreach (var profile in BuiltIn()) profiles[profile.Id] = profile;

        if (Directory.Exists(paths.Profiles))
        {
            foreach (var file in Directory.EnumerateFiles(paths.Profiles, "*.json").Order())
            {
                try
                {
                    var profile = Parse(File.ReadAllText(file), file);
                    profiles[profile.Id] = profile;
                }
                catch (ModManagerException exception)
                {
                    errors.Add(exception.Message);
                }
            }
        }

        return new ProfileLoadResult([.. profiles.Values.OrderBy(profile => profile.Name)], errors);
    }

    public void Save(GameProfile profile)
    {
        profile.Validate();
        JsonFile.Write(Path.Combine(paths.Profiles, profile.Id + ".json"), profile);
    }

    public bool IsBuiltIn(string id) =>
        typeof(GameProfileStore).Assembly.GetManifestResourceInfo($"Profiles.{id}.json") is not null;

    public void Delete(string id)
    {
        if (IsBuiltIn(id))
            throw new ModManagerException($"Built-in game profile \"{id}\" cannot be removed.");

        var file = Path.Combine(paths.Profiles, id + ".json");
        if (File.Exists(file)) File.Delete(file);
    }

    private static IEnumerable<GameProfile> BuiltIn()
    {
        var assembly = typeof(GameProfileStore).Assembly;
        foreach (var name in assembly.GetManifestResourceNames().Where(name => name.StartsWith("Profiles.")))
        {
            using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
            yield return Parse(reader.ReadToEnd(), name);
        }
    }

    private static GameProfile Parse(string json, string source)
    {
        var profile = JsonFile.Deserialize<GameProfile>(json, source);
        profile.Validate();
        return profile;
    }
}
