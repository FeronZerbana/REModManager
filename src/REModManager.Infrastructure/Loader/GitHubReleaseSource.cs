using System.Text.Json;
using REModManager.Core.Common;
using REModManager.Core.Games;
using REModManager.Core.Loader;

namespace REModManager.Infrastructure.Loader;

/// <summary>Official releases of ThirteenAG/Ultimate-ASI-Loader. Only contacted on user request.</summary>
public sealed class GitHubReleaseSource(HttpClient client) : ILoaderReleaseSource
{
    private const string Api = "https://api.github.com/repos/ThirteenAG/Ultimate-ASI-Loader/releases";
    private const string DownloadPrefix = "https://github.com/ThirteenAG/Ultimate-ASI-Loader/";
    private const long MaximumDownload = 100 * 1024 * 1024;

    public async Task<LoaderRelease> GetLatestAsync(GameProfile profile, CancellationToken cancellationToken)
    {
        // "latest" carries the version number; the per-architecture tag carries one archive per proxy name.
        var platform = profile.Architecture == BinaryArchitecture.X64 ? "x64" : "Win32";
        var assetName = $"{Path.GetFileNameWithoutExtension(profile.ProxyDll)}-{platform}.zip";
        using var latest = await GetJsonAsync($"{Api}/latest", cancellationToken);
        using var tagged = await GetJsonAsync($"{Api}/tags/{platform}-latest", cancellationToken);

        var tag = latest.RootElement.GetProperty("tag_name").GetString() ?? string.Empty;
        if (!Version.TryParse(tag.TrimStart('v'), out var version))
            throw new ModManagerException($"Unexpected loader version tag \"{tag}\".");

        foreach (var asset in tagged.RootElement.GetProperty("assets").EnumerateArray())
        {
            if (asset.GetProperty("name").GetString() != assetName) continue;

            var digest = asset.TryGetProperty("digest", out var value) ? value.GetString() : null;
            var url = asset.GetProperty("browser_download_url").GetString();
            if (digest?.StartsWith("sha256:") != true || url?.StartsWith(DownloadPrefix) != true)
                throw new ModManagerException($"{assetName} has no verifiable download.");
            return new LoaderRelease(version, assetName, new Uri(url), digest["sha256:".Length..]);
        }

        throw new ModManagerException($"The loader release has no {assetName}.");
    }

    public async Task DownloadAsync(LoaderRelease release, string destination, CancellationToken cancellationToken)
    {
        await SendAsync(async () =>
        {
            using var response = await client.GetAsync(release.DownloadUri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength > MaximumDownload)
                throw new ModManagerException("The loader download is larger than expected.");
            await using var file = File.Create(destination);
            await response.Content.CopyToAsync(file, cancellationToken);
            return true;
        });
    }

    private Task<JsonDocument> GetJsonAsync(string url, CancellationToken cancellationToken) =>
        SendAsync(async () =>
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.UserAgent.ParseAdd("REModManager");
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            using var response = await client.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();
            return JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        });

    private static async Task<T> SendAsync<T>(Func<Task<T>> send)
    {
        try
        {
            return await send();
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or TaskCanceledException)
        {
            throw new ModManagerException($"Could not reach GitHub: {exception.Message}", exception);
        }
    }
}
