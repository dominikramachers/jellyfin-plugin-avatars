using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.Avatars;

public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>Adresse der Bildliste (images_metadata.json).</summary>
    public string CatalogUrl { get; set; } =
        "https://raw.githubusercontent.com/kalibrado/jf-avatars-images/main/images_metadata.json";

    /// <summary>Wie lange die Bildliste zwischengespeichert wird (Stunden).</summary>
    public int CacheHours { get; set; } = 24;
}
