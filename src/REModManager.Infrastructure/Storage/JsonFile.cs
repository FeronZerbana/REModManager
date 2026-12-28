using System.Text.Json;
using System.Text.Json.Serialization;
using REModManager.Core.Common;

namespace REModManager.Infrastructure.Storage;

public static class JsonFile
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static T Deserialize<T>(string json, string source)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, Options)
                ?? throw new ModManagerException($"{source} is empty.");
        }
        catch (JsonException exception)
        {
            throw new ModManagerException($"{source} is not valid: {exception.Message}", exception);
        }
    }

    public static T Read<T>(string path) => Deserialize<T>(File.ReadAllText(path), path);

    /// <summary>Writes to a temporary file first so a crash cannot leave a truncated file.</summary>
    public static void Write<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(value, Options));
        File.Move(temporary, path, overwrite: true);
    }
}
