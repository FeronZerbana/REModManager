using REModManager.Core.Common;

namespace REModManager.Core.Mods;

public enum ConfigTarget
{
    /// <summary>Deployed inside the numbered plugin folder next to the .asi file.</summary>
    Plugin,

    /// <summary>Deployed in the game root folder next to the executable.</summary>
    Root,
}

public enum RescriptInstallKind
{
    New,
    Upgrade,
    Downgrade,
    Reinstall,
}

/// <summary>Metadata declared inside rescript.yaml at the root of a .rescript package.</summary>
public sealed record RescriptManifest(
    string Name,
    string Version,
    string? PreviewImage = null,
    string? Config = null,
    ConfigTarget ConfigTarget = ConfigTarget.Plugin,
    string? Description = null,
    string? Game = null,
    string? Executable = null)
{
    public RescriptManifest Validate()
    {
        var name = PluginName.Normalize(Name);
        var version = RescriptVersion.Require(Version);
        var description = string.IsNullOrWhiteSpace(Description) ? null : Description.Trim();
        var game = string.IsNullOrWhiteSpace(Game) ? null : Game.Trim();
        var executable = string.IsNullOrWhiteSpace(Executable) ? null : ValidateExecutable(Executable.Trim());
        var previewImage = string.IsNullOrWhiteSpace(PreviewImage) ? null : RelativePath.Require(PreviewImage.Trim());
        var config = string.IsNullOrWhiteSpace(Config) ? null : RelativePath.Require(Config.Trim());

        if (previewImage is not null && !previewImage.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            throw new ModManagerException($"PreviewImage \"{previewImage}\" must be a .png file.");
        if (config is not null && !config.EndsWith(".ini", StringComparison.OrdinalIgnoreCase))
            throw new ModManagerException($"Config \"{config}\" must be a .ini file.");

        return new RescriptManifest(name, version, previewImage, config, ConfigTarget, description, game, executable);
    }

    private static string ValidateExecutable(string value)
    {
        var normalized = RelativePath.Require(value);
        if (RelativePath.FileName(normalized) != normalized || !normalized.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            throw new ModManagerException($"Executable \"{value}\" must be a plain .exe file name.");
        return normalized;
    }
}

public static class PluginName
{
    public static string Normalize(string? rawName)
    {
        var trimmed = (rawName ?? string.Empty).Trim();
        if (trimmed.EndsWith(".asi", StringComparison.OrdinalIgnoreCase)
            || trimmed.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed[..^4].Trim();
        }

        if (trimmed.Length == 0)
            throw new ModManagerException("Enter a name for the plugin file.");
        if (trimmed is "." or ".." || trimmed.EndsWith('.') || trimmed.Contains('/') || trimmed.Contains('\\'))
            throw new ModManagerException($"\"{rawName}\" is not a valid plugin file name.");
        if (trimmed.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new ModManagerException($"\"{rawName}\" contains invalid file name characters.");

        return trimmed;
    }
}

public static class RescriptVersion
{
    public static string Require(string? version)
    {
        var trimmed = (version ?? string.Empty).Trim();
        if (trimmed.Length == 0)
            throw new ModManagerException("rescript.yaml requires a non-empty Version.");
        return trimmed;
    }

    public static int Compare(string incoming, string? current)
    {
        var next = Require(incoming);
        if (string.IsNullOrWhiteSpace(current)) return 1;

        var left = ParseNumericParts(next);
        var right = ParseNumericParts(current);
        if (left is not null && right is not null)
        {
            var count = Math.Max(left.Length, right.Length);
            for (var i = 0; i < count; i++)
            {
                var a = i < left.Length ? left[i] : 0;
                var b = i < right.Length ? right[i] : 0;
                if (a != b) return a.CompareTo(b);
            }

            return 0;
        }

        return StringComparer.OrdinalIgnoreCase.Compare(next.TrimStart('v', 'V'), current.Trim().TrimStart('v', 'V'));
    }

    private static int[]? ParseNumericParts(string version)
    {
        var clean = version.Trim().TrimStart('v', 'V');
        var segments = clean.Split('.');
        if (segments.Length is < 1 or > 4) return null;
        var numbers = new int[segments.Length];
        for (var i = 0; i < segments.Length; i++)
        {
            if (!int.TryParse(segments[i], out numbers[i]) || numbers[i] < 0) return null;
        }

        return numbers;
    }
}
