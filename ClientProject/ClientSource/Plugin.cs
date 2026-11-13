using HarmonyLib;

namespace YAMJCS
{
    public partial class Plugin : IAssemblyPlugin
    {
        // Client-specific code
        public IConfigService? ConfigService { get; set; }
        public IPluginManagementService? PluginService { get; set; }
        public ILoggerService? LoggerService { get; set; }
        public INetworkingService? NetworkingService { get; set; }
        //vars
        internal Harmony? HarmonyInstance;
        internal static Plugin? PluginInstance { get; private set; }
        
        public void Initialize() {
            PluginInstance = this;
            HarmonyInstance = new Harmony("Nockseh.YAMJCS.Client");
            HarmonyInstance.PatchAll(typeof(Plugin).Assembly);
            //init log
            YAMJ.LoggerService = LoggerService;
            //startup message
            var patched = HarmonyInstance.GetPatchedMethods().ToList();
            YAMJ.Log($"Harmony patched {patched.Count} methods on the client side.");
            foreach (var method in patched)
            {
                YAMJ.Log($"Patched: {method.DeclaringType?.FullName}.{method.Name}");
            }
            YAMJ.Log("Client plugin initialized.");
            //RaptorStrideCommand.Register();
        }
        public void PreInitPatching() { }

        public void OnLoadCompleted() {
            if (ConfigService is not null && PluginService is not null) {
                YAMJ.SharedOnLoadCompleted(ConfigService, PluginService, NetworkingService!);   
            }
        }

        public void Dispose() {
            try {
                HarmonyInstance?.UnpatchSelf();
            }
            catch (Exception ex) {
                YAMJ.Log($"Failed to unpatch Harmony: {ex}");
            }
            finally {
                YAMJ.SharedDispose();
                Appraisal.ClearCache();
                YAMJConfig.RebuildTalentDescriptions();
                HarmonyInstance = null;
                PluginInstance = null;
            }
        }
    }
}
