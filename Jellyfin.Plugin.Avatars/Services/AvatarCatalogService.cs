using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Common.Configuration;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Avatars.Services;

public sealed record AvatarEntry(int Id, string Name, string Folder, string Url);

/// <summary>Laedt die Bildliste von GitHub, speichert sie und die Bilder lokal zwischen.</summary>
public sealed class AvatarCatalogService
{
    private const long MaxImageBytes = 5 * 1024 * 1024;

    private static readonly string[] AllowedHosts =
    {
        "raw.githubusercontent.com", "github.com", "cdn.jsdelivr.net", "media.githubusercontent.com"
    };

    private readonly IHttpClientFactory _http;
    private readonly ILogger<AvatarCatalogService> _logger;
    private readonly string _dir;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private List<AvatarEntry> _entries = new();
    private DateTime _loadedUtc = DateTime.MinValue;

    public AvatarCatalogService(IHttpClientFactory http, IApplicationPaths paths, ILogger<AvatarCatalogService> logger)
    {
        _http = http;
        _logger = logger;
        _dir = Path.Combine(paths.DataPath, "jf-avatars");
        Directory.CreateDirectory(Path.Combine(_dir, "img"));
    }

    public async Task<IReadOnlyList<AvatarEntry>> GetCatalogAsync(bool force, CancellationToken ct)
    {
        var cfg = Plugin.Instance?.Configuration ?? new PluginConfiguration();
        var maxAge = TimeSpan.FromHours(Math.Max(1, cfg.CacheHours));
        if (!force && _entries.Count > 0 && DateTime.UtcNow - _loadedUtc < maxAge)
        {
            return _entries;
        }

        await _lock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (!force && _entries.Count > 0 && DateTime.UtcNow - _loadedUtc < maxAge)
            {
                return _entries;
            }

            var file = Path.Combine(_dir, "catalog.json");
            string? json = null;

            // Zuerst die Datei auf der Platte nehmen, wenn sie frisch genug ist.
            if (!force && File.Exists(file) && DateTime.UtcNow - File.GetLastWriteTimeUtc(file) < maxAge)
            {
                json = await File.ReadAllTextAsync(file, ct).ConfigureAwait(false);
            }

            if (json is null)
            {
                try
                {
                    using var client = _http.CreateClient();
                    client.Timeout = TimeSpan.FromSeconds(60);
                    client.DefaultRequestHeaders.UserAgent.ParseAdd("JellyfinAvatarsPlugin/1.0");
                    json = await client.GetStringAsync(cfg.CatalogUrl, ct).ConfigureAwait(false);
                    await File.WriteAllTextAsync(file, json, ct).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogWarning(ex, "Avatare: Bildliste konnte nicht geladen werden");
                    if (File.Exists(file))
                    {
                        json = await File.ReadAllTextAsync(file, ct).ConfigureAwait(false);
                    }
                }
            }

            if (json is not null)
            {
                _entries = Parse(json);
                _loadedUtc = DateTime.UtcNow;
                _logger.LogInformation("Avatare: {Count} Bilder in der Liste", _entries.Count);
            }

            return _entries;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<(byte[] Data, string Mime)?> GetImageAsync(int id, CancellationToken ct)
    {
        var list = await GetCatalogAsync(false, ct).ConfigureAwait(false);
        if (id < 0 || id >= list.Count)
        {
            return null;
        }

        var url = list[id].Url;
        var name = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(url)))[..32] + ".bin";
        var path = Path.Combine(_dir, "img", name);

        byte[] data;
        if (File.Exists(path))
        {
            data = await File.ReadAllBytesAsync(path, ct).ConfigureAwait(false);
        }
        else
        {
            using var client = _http.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(30);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("JellyfinAvatarsPlugin/1.0");
            using var resp = await client.GetAsync(new Uri(url), HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                _logger.LogWarning("Avatare: {Url} lieferte {Status}", url, (int)resp.StatusCode);
                return null;
            }

            if (resp.Content.Headers.ContentLength > MaxImageBytes)
            {
                return null;
            }

            data = await resp.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
            if (data.Length == 0 || data.Length > MaxImageBytes)
            {
                return null;
            }

            await File.WriteAllBytesAsync(path, data, ct).ConfigureAwait(false);
        }

        return (data, DetectMime(data));
    }

    private static List<AvatarEntry> Parse(string json)
    {
        var result = new List<AvatarEntry>();
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array)
        {
            return result;
        }

        foreach (var el in doc.RootElement.EnumerateArray())
        {
            if (el.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var url = el.TryGetProperty("url", out var u) && u.ValueKind == JsonValueKind.String ? u.GetString() : null;
            if (string.IsNullOrWhiteSpace(url) || !IsAllowed(url))
            {
                continue;
            }

            var name = el.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() ?? string.Empty : string.Empty;
            var folder = el.TryGetProperty("folder", out var f) && f.ValueKind == JsonValueKind.String ? f.GetString() ?? string.Empty : string.Empty;
            result.Add(new AvatarEntry(result.Count, name, folder, url));
        }

        return result;
    }

    private static bool IsAllowed(string url)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && AllowedHosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase);
    }

    private static string DetectMime(byte[] d)
    {
        if (d.Length > 3 && d[0] == 0x89 && d[1] == 0x50)
        {
            return "image/png";
        }

        if (d.Length > 2 && d[0] == 0xFF && d[1] == 0xD8)
        {
            return "image/jpeg";
        }

        if (d.Length > 3 && d[0] == 0x47 && d[1] == 0x49 && d[2] == 0x46)
        {
            return "image/gif";
        }

        if (d.Length > 12 && d[0] == 0x52 && d[1] == 0x49 && d[8] == 0x57 && d[9] == 0x45)
        {
            return "image/webp";
        }

        return "image/png";
    }
}
