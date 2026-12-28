using System.Diagnostics;
using REModManager.Core.Games;

namespace REModManager.Infrastructure.Games;

public sealed class GameProcessProbe : IGameProcessProbe
{
    public bool IsRunning(GameProfile profile)
    {
        var processes = Process.GetProcessesByName(profile.ProcessName);
        foreach (var process in processes) process.Dispose();
        return processes.Length > 0;
    }
}
