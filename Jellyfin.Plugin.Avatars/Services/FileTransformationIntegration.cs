using System;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Avatars.Services;

/// <summary>
/// Traegt ueber das Plugin File Transformation (per Reflection) das Skript in die index.html des Web-Clients ein.
/// Das passiert bei jedem Serverstart neu und ueberlebt daher Updates des Web-Clients.
/// </summary>
public sealed class FileTransformationIntegration : BackgroundService
{
    private readonly ILogger<FileTransformationIntegration> _logger;

    public FileTransformationIntegration(ILogger<FileTransformationIntegration> logger)
    {
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Mehrere Versuche, falls File Transformation seine Registrierung erst kurz nach dem Start bereit hat.
        foreach (var delay in new[] { 0, 10, 30, 60 })
        {
            try
            {
                if (delay > 0)
                {
                    await Task.Delay(TimeSpan.FromSeconds(delay), stoppingToken).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }

            if (TryRegister())
            {
                return;
            }
        }

        _logger.LogWarning("Avatare: Registrierung bei File Transformation nicht gelungen; ist das Plugin File Transformation installiert?");
    }

    private bool TryRegister()
    {
        try
        {
            var asm = AssemblyLoadContext.All
                .SelectMany(c => c.Assemblies)
                .FirstOrDefault(a => a.FullName?.Contains(".FileTransformation", StringComparison.Ordinal) ?? false);
            if (asm is null)
            {
                return false;
            }

            var type = asm.GetType("Jellyfin.Plugin.FileTransformation.PluginInterface");
            var method = type?.GetMethod("RegisterTransformation");
            if (method is null)
            {
                _logger.LogWarning("Avatare: File Transformation hat keine Methode RegisterTransformation (inkompatible Version?)");
                return false;
            }

            var json = JsonSerializer.Serialize(new
            {
                id = Plugin.PluginGuid,
                fileNamePattern = "index.html",
                callbackAssembly = typeof(FileTransformationIntegration).Assembly.FullName,
                callbackClass = typeof(FileTransformationIntegration).FullName,
                callbackMethod = nameof(TransformIndexHtml)
            });

            var paramType = method.GetParameters()[0].ParameterType;
            var parse = paramType == typeof(string) ? null : paramType.GetMethod("Parse", new[] { typeof(string) });
            var arg = parse is not null ? parse.Invoke(null, new object[] { json })! : json;
            method.Invoke(null, new[] { arg });

            _logger.LogInformation("Avatare: Skript bei File Transformation {Version} registriert", asm.GetName().Version);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Avatare: Registrierung bei File Transformation fehlgeschlagen");
            return false;
        }
    }

    /// <summary>Wird von File Transformation aufgerufen: fuegt das Skript vor &lt;/body&gt; ein.</summary>
    public static string TransformIndexHtml(object payload)
    {
        var contents = ExtractContents(payload);

        if (contents.Contains("JfAvatars/ClientScript", StringComparison.Ordinal))
        {
            return contents;
        }

        var version = typeof(Plugin).Assembly.GetName().Version?.ToString() ?? "0";
        var tag = "<script src=\"../JfAvatars/ClientScript?v=" + version + "\" defer></script>";
        var idx = contents.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase);
        return idx < 0 ? contents : contents.Insert(idx, tag);
    }

    private static string ExtractContents(object payload)
    {
        if (payload is null)
        {
            throw new InvalidOperationException("File Transformation hat kein Callback-Payload uebergeben.");
        }

        var text = payload as string ?? payload.ToString();
        if (!string.IsNullOrWhiteSpace(text))
        {
            try
            {
                return ExtractContentsFromJson(text);
            }
            catch (JsonException)
            {
                if (text.Contains("<html", StringComparison.OrdinalIgnoreCase))
                {
                    return text;
                }
            }
        }

        throw new InvalidOperationException("Der HTML-Inhalt konnte aus dem File-Transformation-Payload nicht gelesen werden.");
    }

    private static string ExtractContentsFromJson(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Object ||
            !document.RootElement.TryGetProperty("contents", out var contents) ||
            contents.ValueKind != JsonValueKind.String)
        {
            throw new InvalidOperationException("Im File-Transformation-Payload fehlt das Feld 'contents'.");
        }

        var html = contents.GetString();
        if (string.IsNullOrWhiteSpace(html))
        {
            throw new InvalidOperationException("Das Feld 'contents' im File-Transformation-Payload ist leer.");
        }

        return html;
    }
}
