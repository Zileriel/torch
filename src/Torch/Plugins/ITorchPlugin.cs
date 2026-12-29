namespace Torch.Plugins;

/// <summary>Explicitly registered, game-owned engine extension.</summary>
public interface ITorchPlugin
{
    string Id { get; }
    void Start(Scene scene);
    void Stop();
}

internal sealed class PluginHost : IDisposable
{
    private readonly List<ITorchPlugin> started = [];
    public void Start(IEnumerable<ITorchPlugin> plugins, Scene scene)
    {
        ArgumentNullException.ThrowIfNull(plugins);
        ArgumentNullException.ThrowIfNull(scene);
        var list = plugins.ToArray();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var plugin in list)
            if (plugin is null || string.IsNullOrWhiteSpace(plugin.Id) || !ids.Add(plugin.Id))
                throw new ArgumentException("Plugins need unique, nonempty IDs.", nameof(plugins));
        foreach (var plugin in list)
        {
            plugin.Start(scene);
            started.Add(plugin);
        }
    }

    public void Dispose()
    {
        List<Exception>? errors = null;
        for (var i = started.Count - 1; i >= 0; i--)
            try { started[i].Stop(); }
            catch (Exception e) { (errors ??= []).Add(e); }
        started.Clear();
        if (errors is not null) throw new AggregateException("Plugin shutdown failed.", errors);
    }
}
