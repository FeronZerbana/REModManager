using REModManager.Core.Mods;
using REModManager.Infrastructure.Storage;

namespace REModManager.Infrastructure.Mods;

internal static class HookManifestFile
{
    public static IReadOnlyList<DeclaredHook> Read(string path)
    {
        var manifest = JsonFile.Read<HookManifest>(path);
        manifest.Validate();
        return manifest.Hooks;
    }
}
