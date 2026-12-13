using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Avatars.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.Avatars.Api;

public sealed record CatalogItemDto(
    [property: JsonPropertyName("i")] int I,
    [property: JsonPropertyName("n")] string N,
    [property: JsonPropertyName("f")] string F);

public sealed record CatalogDto(
    [property: JsonPropertyName("folders")] string[] Folders,
    [property: JsonPropertyName("items")] CatalogItemDto[] Items);

/// <summary>Endpunkte fuer das Web-Skript: Skript selbst, Bildliste und Bildabruf.</summary>
[ApiController]
[Route("JfAvatars")]
[Authorize]
public class AvatarsController : ControllerBase
{
    private readonly AvatarCatalogService _catalog;

    public AvatarsController(AvatarCatalogService catalog)
    {
        _catalog = catalog;
    }

    /// <summary>Das Skript, das File Transformation in die index.html einträgt (ohne Anmeldung, enthaelt keine Daten).</summary>
    [HttpGet("ClientScript")]
    [AllowAnonymous]
    public ActionResult ClientScript()
    {
        using var stream = typeof(Plugin).Assembly.GetManifestResourceStream(typeof(Plugin).Namespace + ".Web.client.js");
        if (stream is null)
        {
            return NotFound();
        }

        using var reader = new StreamReader(stream, Encoding.UTF8);
        Response.Headers["Cache-Control"] = "public, max-age=300";
        return Content(reader.ReadToEnd(), "text/javascript; charset=utf-8");
    }

    /// <summary>Bildliste (Name, Ordner) fuer angemeldete Nutzer.</summary>
    [HttpGet("Catalog")]
    public async Task<ActionResult<CatalogDto>> GetCatalog(CancellationToken ct)
    {
        var list = await _catalog.GetCatalogAsync(false, ct).ConfigureAwait(false);
        var folders = list.Select(e => e.Folder).Where(f => f.Length > 0).Distinct().OrderBy(f => f).ToArray();
        var items = list.Select(e => new CatalogItemDto(e.Id, e.Name, e.Folder)).ToArray();
        return Ok(new CatalogDto(folders, items));
    }

    /// <summary>Ein Bild der Liste (oeffentliche Avatarbilder, daher ohne Anmeldung, damit img-Tags funktionieren).</summary>
    [HttpGet("Image/{id:int}")]
    [AllowAnonymous]
    public async Task<ActionResult> GetImage(int id, CancellationToken ct)
    {
        var img = await _catalog.GetImageAsync(id, ct).ConfigureAwait(false);
        if (img is null)
        {
            return NotFound();
        }

        Response.Headers["Cache-Control"] = "public, max-age=86400";
        return File(img.Value.Data, img.Value.Mime);
    }

    /// <summary>Bildliste neu von GitHub laden (nur Administratoren).</summary>
    [HttpPost("Refresh")]
    [Authorize(Policy = "RequiresElevation")]
    public async Task<ActionResult> Refresh(CancellationToken ct)
    {
        var list = await _catalog.GetCatalogAsync(true, ct).ConfigureAwait(false);
        return Ok(new { count = list.Count });
    }
}
