using Jellyfin.Plugin.Gramedia.Providers;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.Gramedia;

/// <summary>
/// Registers Gramedia plugin services.
/// </summary>
public sealed class PluginServiceRegistrator : IPluginServiceRegistrator
{
    /// <summary>
    /// The name of the HTTP client used for Gramedia API requests.
    /// </summary>
    public const string HttpClientName = "Gramedia";

    /// <inheritdoc />
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddHttpClient(HttpClientName);
        serviceCollection.AddSingleton<GramediaProvider>();
    }
}
