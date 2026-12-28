using System.Text.RegularExpressions;
using REModManager.Core.Common;

namespace REModManager.Core.Games;

/// <summary>Everything the manager needs to know about a supported game.</summary>
public sealed partial record GameProfile
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required string Executable { get; init; }

    public required BinaryArchitecture Architecture { get; init; }

    public required string ProxyDll { get; init; }

    public string PluginFolder { get; init; } = "scripts";

    public int? SteamAppId { get; init; }

    public string ProcessName => Path.GetFileNameWithoutExtension(Executable);

    /// <summary>The single file the loader chains to instead of the system DLL.</summary>
    public string ChainedDll => Path.GetFileNameWithoutExtension(ProxyDll) + "Hooked.dll";

    public void Validate()
    {
        if (!IdPattern().IsMatch(Id))
            throw new ModManagerException($"Game profile id \"{Id}\" must use lowercase letters, digits and hyphens.");
        if (string.IsNullOrWhiteSpace(Name))
            throw new ModManagerException($"Game profile \"{Id}\" has no name.");
        if (Architecture == BinaryArchitecture.Unknown)
            throw new ModManagerException($"Game profile \"{Id}\" must declare X86 or X64.");
        RequireFileName(Executable, ".exe");
        RequireFileName(ProxyDll, ".dll");

        // Ultimate ASI Loader only scans these two folders by name.
        if (PluginFolder is not ("scripts" or "plugins"))
            throw new ModManagerException($"Game profile \"{Id}\" must use \"scripts\" or \"plugins\" as plugin folder.");
    }

    private void RequireFileName(string value, string extension)
    {
        var valid = RelativePath.IsSafe(value)
            && RelativePath.FileName(value) == value
            && value.EndsWith(extension, StringComparison.OrdinalIgnoreCase);
        if (!valid)
            throw new ModManagerException($"Game profile \"{Id}\": \"{value}\" is not a valid {extension} file name.");
    }

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex IdPattern();
}
