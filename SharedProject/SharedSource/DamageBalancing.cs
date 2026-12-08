using HarmonyLib;

namespace YAMJCS;

internal static partial class PatchTargets {
    internal static MethodBase CharacterHealth_GetResistance =>
        AccessTools.Method(
            typeof(CharacterHealth),
            nameof(CharacterHealth.GetResistance)
            ) ??
        throw new Exception("CharacterHealth.GetResistance() not found");
    
    internal static MethodBase CharacterHealth_CalculateMaxVitality =>
        AccessTools.Method(
            typeof(CharacterHealth),
            nameof(CharacterHealth.CalculateMaxVitality)
            ) ??
        throw new Exception("CharacterHealth.CalculateMaxVitality() not found");
}

public class DamageBalancing { }


[HarmonyPatch] // applies global weakness/resistances to pRaptors
internal static class IncomingDamageMultiplier {
    static MethodBase TargetMethod() => PatchTargets.CharacterHealth_GetResistance;
    
    static void Postfix(CharacterHealth __instance, AfflictionPrefab afflictionPrefab, ref float __result) {
        if (!YAMJ.IsPlayerRaptor(__instance.Character)) { return; }
        
        float multiplier = YAMJConfig.GetIncomingMultiplier(afflictionPrefab);
        if (multiplier == 1f) { return; }
        __result = 1f - (1f - __result) * multiplier;
    }
}

[HarmonyPatch] //changes pRaptor max Vitality
internal static class MaxHealthOverride {
    static MethodBase TargetMethod() => PatchTargets.CharacterHealth_CalculateMaxVitality;
    
    static void Prefix(CharacterHealth __instance) {
        if (!YAMJ.IsPlayerRaptor(__instance.Character)) { return; }
        __instance.Character.Params.Health.Vitality = YAMJConfig.MaxVitality;
    }
}