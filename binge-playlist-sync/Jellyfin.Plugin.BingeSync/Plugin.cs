using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.BingeSync;

public sealed class Plugin(IApplicationPaths paths, IXmlSerializer serializer)
    : BasePlugin<BasePluginConfiguration>(paths, serializer), IHasWebPages
{
    public override string Name => "Media Harbour Plugin";
    public override string Description => "Syncs Binge playlists, playlist progress, IPTV Favourites and Recently Watched for each Jellyfin user, with Hidden Titles PIN recovery.";
    public IEnumerable<PluginPageInfo> GetPages()
    {
        yield return new PluginPageInfo
        {
            Name = "MediaHarbourPin",
            EmbeddedResourcePath = "Jellyfin.Plugin.BingeSync.HiddenTitlesPin.html"
        };
    }

    public override Guid Id => Guid.Parse("ec199d02-59bc-4ad2-89b4-38011fa74983");
}

public sealed class ServiceRegistrator : IPluginServiceRegistrator
{
    public void RegisterServices(IServiceCollection services, IServerApplicationHost applicationHost)
    {
        services.AddSingleton<PlaylistStore>();
        services.AddSingleton<IptvStore>();
        services.AddSingleton<HiddenTitlesPinStore>();
        services.Configure<MvcOptions>(options => options.Conventions.Add(new BingeControllerConvention()));
    }
}


// Jellyfin can discover controllers from superseded copies of the plugin.
// Keep one controller without deleting files or changing the sync routes.
internal sealed class BingeControllerConvention : IApplicationModelConvention
{
    public void Apply(ApplicationModel application)
    {
        var controllerType = typeof(BingePlaylistsController);
        var assemblyName = controllerType.Assembly.GetName().Name;
        var controllers = application.Controllers
            .Where(controller => controller.ControllerType.FullName == controllerType.FullName
                && controller.ControllerType.Assembly.GetName().Name == assemblyName)
            .OrderByDescending(controller => controller.ControllerType.Assembly.GetName().Version)
            .ThenByDescending(controller => controller.ControllerType.AsType() == controllerType)
            .ToArray();

        foreach (var duplicate in controllers.Skip(1))
        {
            application.Controllers.Remove(duplicate);
        }
    }
}
