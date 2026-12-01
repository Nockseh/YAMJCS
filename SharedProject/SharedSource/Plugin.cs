using Barotrauma.Plugins;

namespace YAMJCS;

public partial class Plugin : IBarotraumaPlugin {
    internal static readonly IDebugConsole DebugConsole = PluginServiceProvider.GetService<IDebugConsole>();
    internal static readonly IHarmonyProvider HarmonyProvider = PluginServiceProvider.GetService<IHarmonyProvider>();
    internal static readonly ISettingsService SettingsService = PluginServiceProvider.GetService<ISettingsService>();

    internal static Plugin? PluginInstance { get; private set; }
    
    public void Init() {
        PluginInstance = this;

        HarmonyProvider.PatchAll();

        List<MethodBase> patched = HarmonyProvider.GetHarmony().GetPatchedMethods().ToList();
        YAMJ.Log($"Harmony patched {patched.Count} methods.");
        foreach (MethodBase method in patched) {
            YAMJ.Log($"Patched: {method.DeclaringType?.FullName}.{method.Name}");
        }

        YAMJConfig.RegisterSettings(SettingsService);

        InitProjectSpecific();

        YAMJ.Log("Plugin initialized.");
    }

    //runs after xml loaded
    public void OnContentLoaded() {
        YAMJ.SharedOnLoadCompleted();
    }

    public void Dispose() {
        //harmony patches made through IHarmonyProvider are unpatched automatically
        YAMJ.SharedDispose();
        DisposeProjectSpecific();
        PluginInstance = null;
        YAMJ.Log("Plugin unloaded.");
    }

    public partial void InitProjectSpecific();
    public partial void DisposeProjectSpecific();
}
