using HarmonyLib;
using Microsoft.Xna.Framework.Input;

namespace YAMJCS;

internal static partial class YAMJ
{
    // Constants //
    internal const string PlayerRaptorSpecies = "Mudraptor_player";
    internal static readonly Identifier PlayerRaptorSpeciesId = "Mudraptor_player".ToIdentifier();
    internal const string PlayerRaptorHuskSpecies = "Mudraptor_playerhusk"; //todo convert to id
    internal const string PlayerRaptorJobName = "playerMudraptorJob"; //todo convert to id
    internal static readonly Identifier PlayerRaptorJobId = "playerMudraptorJob".ToIdentifier();
    internal static readonly Identifier RaptorBabySpecies = "RaptorBaby".ToIdentifier();
    internal static readonly Identifier RaptorBabyItemId = "raptorBabyItem".ToIdentifier();
    internal static readonly Identifier RaptorOnlyTag = "yamjraptoronly".ToIdentifier();
    internal static readonly Identifier[] BasicFood = [ Id("food"), Id("monsterfood"), Id("plant") ];
    internal static readonly Identifier[] MechanicFood = [ Id("ore"),Id("scrap") ];
    internal static readonly Identifier[] EngineerFood = [ Id("reactorfuel"),Id("fulgurium"),Id("thorium"),Id("uranium"),Id("uraniumore"),Id("brockite"),Id("thorianite") ];
    internal static readonly Identifier[] DoctorFood = [ Id("unidentifiedgeneticmaterial"), Id("geneticmaterial") ];
    internal static readonly Identifier[] ShrapnelAmmo = [ Id("munition_core"),Id("munition_tip") ];
    // vars
    
    internal static ItemPrefab? RaptorBabyItemPrefab;
    internal static CharacterPrefab? PlayerRaptorPrefab;
    
    // IDebugConsole now prefixes messages with [ContentPackage][Plugin].
    internal static void Log(string message) {
        Plugin.DebugConsole.NewMessage(message);
    }
    internal static void LogWarning(string message) {
        Plugin.DebugConsole.AddWarning(message);
    }
    internal static void LogError(string message, Exception? exception = null) {
        Plugin.DebugConsole.ThrowError(message, exception);
    }

    // Helper Functions //
    internal static Identifier Id(string str) {
        return str.ToIdentifier();
    }
    
    internal static CharacterPrefab? FindPlayerRaptorPrefab() {
        if (PlayerRaptorPrefab is null) {
            PlayerRaptorPrefab = CharacterPrefab.FindBySpeciesName(PlayerRaptorSpecies.ToIdentifier());
            if (PlayerRaptorPrefab is null) {throw new Exception("critical error: PlayerRaptor species prefab not found.");}
        }
        return PlayerRaptorPrefab;
    }
    internal static ItemPrefab? FindRaptorBabyItemPrefab() {
        if (RaptorBabyItemPrefab is null) {
            ItemPrefab.Prefabs.TryGet(RaptorBabyItemId, out ItemPrefab? prefab);
            RaptorBabyItemPrefab = prefab;
        }
        return RaptorBabyItemPrefab;
    }
    
    internal static bool HasPlayerRaptorJob(CharacterInfo? characterInfo) {
        Identifier? jobId = characterInfo?.Job?.Prefab?.Identifier;
        return jobId == PlayerRaptorJobId;
    }

    internal static bool IsPlayerRaptor(Character? character) {
        if (character is null) return false;
        if (character.SpeciesName == PlayerRaptorSpeciesId) {
            return true;
        } else {
            return false;
        }
    }
    internal static bool IsRaptorBaby(Character? character) {
        return character is not null && character.SpeciesName == RaptorBabySpecies;
    }
    
    internal static bool HasAnyTalent(Character character, Identifier[] talentIds) {
        foreach (Identifier talent in talentIds) {
            if (character.HasTalent(talent)) { return true; }
        }
        return false;
    }
    
    internal static void ApplyAtMaxStrength(Character? character, AfflictionPrefab? prefab) {
        if (character is null || character.Removed || prefab is null) { return; }

        CharacterHealth? health = character.CharacterHealth;
        if (health is null) { return; }

        float vitalityScale = health.MaxVitality / 100f;
        if (vitalityScale <= 0f) { vitalityScale = 1f; }

        health.AddAffliction(prefab.Instantiate(prefab.MaxStrength * vitalityScale));
    }
    
    internal static void SetHint(Character target, LocalizedString hint) {
        if (target.onCustomInteract is not null) { return; } //dont overwrite existing prompts
        target.SetCustomInteract(null, hint);
    }
    
    //Shared
    internal static void SharedDispose() {
        YAMJConfig.DisposeConfig();
    }

    internal static void SharedOnLoadCompleted() {
        // First bake, now that the prefabs the config writes into exist.
        YAMJConfig.ReapplyAllXml();
    }
}

internal static class AfflictionIds {
    internal static readonly Identifier Hunger = "yamjHunger".ToIdentifier();
    internal static readonly Identifier Satiated = "yamjSatiated".ToIdentifier();
    internal static readonly Identifier Eating = "yamjEating".ToIdentifier();
    internal static readonly Identifier OreInGut = "yamjOreInGut".ToIdentifier();
    internal static readonly Identifier MetalInGut = "yamjMetalInGut".ToIdentifier();
    internal static readonly Identifier Reactive = "yamjReactive".ToIdentifier();
    internal static readonly Identifier Infection = "yamjZombieInfection".ToIdentifier();
    internal static readonly Identifier InfectionCooldown = "yamjZombieInfectionCooldown".ToIdentifier();
    internal static readonly Identifier SicBuff = "yamjSicBuff".ToIdentifier();
    internal static readonly Identifier SicCooldown = "yamjSicCooldown".ToIdentifier();
    internal static readonly Identifier SicAwayBuff = "yamjSicAwayBuff".ToIdentifier();
    internal static readonly Identifier CaptainProxBuff = "yamjCaptainProxBuff".ToIdentifier();
    internal static readonly Identifier Marked = "yamjMarked".ToIdentifier();
    internal static readonly Identifier ClearVision = "yamjClearVision".ToIdentifier();
    internal static readonly Identifier VouchBuff = "yamjVouchBuff".ToIdentifier();
    internal static readonly Identifier HarnessDischarge = "yamjHarnessDischarge".ToIdentifier();
    internal static readonly Identifier Neurotoxin = "yamjNeurotoxin".ToIdentifier();
}

internal static class AfflictionPrefabs {
    private static AfflictionPrefab FindAfflictionPrefab(Identifier id) {
        AfflictionPrefab.Prefabs.TryGet(id, out AfflictionPrefab? prefab);
        if (prefab is null) {
            throw new Exception($"Affliction prefab {id} not found");
        }
        return prefab;
    }
    
    private static AfflictionPrefab? hunger;
    internal static AfflictionPrefab Hunger => hunger ??= FindAfflictionPrefab(AfflictionIds.Hunger);
    
    private static AfflictionPrefab? satiated;
    internal static AfflictionPrefab Satiated => satiated ??= FindAfflictionPrefab(AfflictionIds.Satiated);
    
    private static AfflictionPrefab? eating;
    internal static AfflictionPrefab Eating => eating ??= FindAfflictionPrefab(AfflictionIds.Eating);
    
    private static AfflictionPrefab? oreInGut;
    internal static AfflictionPrefab OreInGut => oreInGut ??= FindAfflictionPrefab(AfflictionIds.OreInGut);
    
    private static AfflictionPrefab? metalInGut;
    internal static AfflictionPrefab MetalInGut => metalInGut ??= FindAfflictionPrefab(AfflictionIds.MetalInGut);

    private static AfflictionPrefab? reactive;
    internal static AfflictionPrefab Reactive => reactive ??= FindAfflictionPrefab(AfflictionIds.Reactive);
    
    private static AfflictionPrefab? infection;
    internal static AfflictionPrefab Infection => infection ??= FindAfflictionPrefab(AfflictionIds.Infection);

    private static AfflictionPrefab? infectionCooldown;
    internal static AfflictionPrefab InfectionCooldown => infectionCooldown ??= FindAfflictionPrefab(AfflictionIds.InfectionCooldown);

    private static AfflictionPrefab? sicBuff;
    internal static AfflictionPrefab SicBuff => sicBuff ??= FindAfflictionPrefab(AfflictionIds.SicBuff);

    private static AfflictionPrefab? sicCooldown;
    internal static AfflictionPrefab SicCooldown => sicCooldown ??= FindAfflictionPrefab(AfflictionIds.SicCooldown);

    private static AfflictionPrefab? sicAwayBuff;
    internal static AfflictionPrefab SicAwayBuff => sicAwayBuff ??= FindAfflictionPrefab(AfflictionIds.SicAwayBuff);

    private static AfflictionPrefab? captainProxBuff;
    internal static AfflictionPrefab CaptainProxBuff => captainProxBuff ??= FindAfflictionPrefab(AfflictionIds.CaptainProxBuff);

    private static AfflictionPrefab? marked;
    internal static AfflictionPrefab Marked => marked ??= FindAfflictionPrefab(AfflictionIds.Marked);

    private static AfflictionPrefab? harnessDischarge;
    internal static AfflictionPrefab HarnessDischarge => harnessDischarge ??= FindAfflictionPrefab(AfflictionIds.HarnessDischarge);

    private static AfflictionPrefab? neurotoxin;
    internal static AfflictionPrefab Neurotoxin => neurotoxin ??= FindAfflictionPrefab(AfflictionIds.Neurotoxin);
}
