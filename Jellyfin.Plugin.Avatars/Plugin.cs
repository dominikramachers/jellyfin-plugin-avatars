using System;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Serialization;

namespace Jellyfin.Plugin.Avatars;

/// <summary>Plugin-Einstiegspunkt.</summary>
public class Plugin : BasePlugin<PluginConfiguration>
{
    public const string PluginGuid = "b3a6e2f1-5c47-4d9e-8f21-6a0d7c9e4b15";

    public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
        : base(applicationPaths, xmlSerializer)
    {
        Instance = this;
    }

    public static Plugin? Instance { get; private set; }

    public override string Name => "Avatare";

    public override Guid Id => Guid.Parse(PluginGuid);
}
