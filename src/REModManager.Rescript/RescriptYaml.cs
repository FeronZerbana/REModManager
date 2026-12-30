using REModManager.Core.Common;
using REModManager.Core.Mods;
using YamlDotNet.Core;
using YamlDotNet.Serialization;

namespace REModManager.Rescript;

/// <summary>Reads and writes rescript.yaml manifests.</summary>
public static class RescriptYaml
{
    public const string FileName = "rescript.yaml";

    private static readonly IDeserializer Deserializer = new DeserializerBuilder()
        .WithCaseInsensitivePropertyMatching()
        .IgnoreUnmatchedProperties()
        .Build();

    private static readonly ISerializer Serializer = new SerializerBuilder().Build();

    public static RescriptManifest Parse(string yaml, string source = FileName)
    {
        YamlDto? dto;
        try
        {
            dto = Deserializer.Deserialize<YamlDto>(yaml);
        }
        catch (YamlException exception)
        {
            throw new ModManagerException($"{source}: invalid YAML ({exception.Message}).", exception);
        }

        if (dto is null)
            throw new ModManagerException($"{source}: manifest cannot be empty.");

        var target = ParseTarget(dto.ConfigTarget, source);
        return new RescriptManifest(
            dto.Name ?? string.Empty,
            dto.Version ?? string.Empty,
            dto.PreviewImage,
            dto.Config,
            target,
            dto.Description,
            dto.Game,
            dto.Executable).Validate();
    }

    public static string Serialize(RescriptManifest manifest)
    {
        var validated = manifest.Validate();
        var dto = new YamlDto
        {
            Name = validated.Name,
            Version = validated.Version,
            Description = validated.Description ?? string.Empty,
            Game = validated.Game ?? string.Empty,
            Executable = validated.Executable ?? string.Empty,
            PreviewImage = validated.PreviewImage ?? string.Empty,
            Config = validated.Config ?? string.Empty,
            ConfigTarget = validated.ConfigTarget.ToString().ToLowerInvariant(),
        };
        return Serializer.Serialize(dto);
    }

    private static ConfigTarget ParseTarget(string? raw, string source)
    {
        if (string.IsNullOrWhiteSpace(raw)) return ConfigTarget.Plugin;
        return raw.Trim().ToLowerInvariant() switch
        {
            "plugin" => ConfigTarget.Plugin,
            "root" => ConfigTarget.Root,
            _ => throw new ModManagerException($"{source}: ConfigTarget \"{raw}\" must be \"plugin\" or \"root\"."),
        };
    }

    private sealed class YamlDto
    {
        public string? Name { get; set; }

        public string? Version { get; set; }

        public string? Description { get; set; }

        public string? Game { get; set; }

        public string? Executable { get; set; }

        public string? PreviewImage { get; set; }

        public string? Config { get; set; }

        public string? ConfigTarget { get; set; }
    }
}
