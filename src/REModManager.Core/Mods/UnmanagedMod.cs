namespace REModManager.Core.Mods;

/// <summary>A plugin found in the game folder that this manager did not deploy.</summary>
public sealed record UnmanagedMod(string GamePath, string Sha256, DeploymentMode Mode);
