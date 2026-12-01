using Barotrauma.Plugins;

namespace YAMJCS;

public partial class Plugin {
    public partial void InitProjectSpecific() {
        RaptorSitPose.InitializeNetworking();
    }

    public partial void DisposeProjectSpecific() {
        Appraisal.ClearCache();
        YAMJConfig.RebuildTalentDescriptions();
    }
}
