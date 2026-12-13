using Jellyfin.Plugin.Avatars.Services;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.Avatars;

public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddSingleton<AvatarCatalogService>();

        // Traegt das Skript bei jedem Serverstart ueber File Transformation in die index.html ein.
        serviceCollection.AddHostedService<FileTransformationIntegration>();
    }
}
